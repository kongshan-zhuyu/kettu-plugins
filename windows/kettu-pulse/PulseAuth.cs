using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Standard RFC 7748 X25519 + DPAPI desktop identity + loopback peer process check.
static class X25519 {
    static readonly BigInteger P=(BigInteger.One<<255)-19;
    static readonly BigInteger A24=new BigInteger(121665);
    static readonly byte[] BasePoint=CreateBasePoint();
    static byte[] CreateBasePoint(){var b=new byte[32];b[0]=9;return b;}

    internal static byte[] Clamp(byte[] scalar){
        if(scalar==null || scalar.Length!=32)throw new ArgumentException("scalar");
        var k=(byte[])scalar.Clone();
        k[0]&=248;k[31]&=127;k[31]|=64;
        return k;
    }
    static BigInteger DecodeU(byte[] u){
        if(u==null || u.Length!=32)throw new ArgumentException("u");
        var copy=new byte[33];
        Buffer.BlockCopy(u,0,copy,0,32);
        copy[31]&=127;
        return new BigInteger(copy)%P;
    }
    static byte[] EncodeU(BigInteger u){
        u%=P;if(u<0)u+=P;
        var raw=u.ToByteArray();
        var res=new byte[32];
        Buffer.BlockCopy(raw,0,res,0,Math.Min(32,raw.Length));
        return res;
    }
    static BigInteger Mod(BigInteger v){var r=v%P;return r<0?r+P:r;}
    static BigInteger Mul(BigInteger a,BigInteger b){return (a*b)%P;}

    internal static byte[] ScalarMult(byte[] scalar,byte[] uBytes){
        var k=Clamp(scalar);
        var u=DecodeU(uBytes);
        BigInteger x1=u,x2=BigInteger.One,z2=BigInteger.Zero,x3=u,z3=BigInteger.One;
        int swap=0;
        for(int t=254;t>=0;t--){
            int kt=(k[t>>3]>>(t&7))&1;
            swap^=kt;
            if(swap!=0){
                var tx=x2;x2=x3;x3=tx;
                var tz=z2;z2=z3;z3=tz;
            }
            swap=kt;
            var a=Mod(x2+z2);
            var aa=Mul(a,a);
            var b=Mod(x2-z2);
            var bb=Mul(b,b);
            var e=Mod(aa-bb);
            var c=Mod(x3+z3);
            var d=Mod(x3-z3);
            var da=Mul(d,a);
            var cb=Mul(c,b);
            var s1=Mod(da+cb);
            x3=Mul(s1,s1);
            var s2=Mod(da-cb);
            z3=Mul(x1,Mul(s2,s2));
            x2=Mul(aa,bb);
            z2=Mul(e,Mod(aa+Mul(A24,e)));
        }
        if(swap!=0){
            var tx=x2;x2=x3;x3=tx;
            var tz=z2;z2=z3;z3=tz;
        }
        var inv=BigInteger.ModPow(z2,P-2,P);
        return EncodeU(Mul(x2,inv));
    }
    internal static byte[] PublicKey(byte[] priv){return ScalarMult(priv,BasePoint);}
    internal static bool IsAllZero(byte[] data){
        if(data==null || data.Length==0)return true;
        int acc=0;for(int i=0;i<data.Length;i++)acc|=data[i];
        return acc==0;
    }
    internal static byte[] RandomBytes(int size){
        var b=new byte[size];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
        return b;
    }
    internal static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
    internal static byte[] FromHex(string hex){
        if(hex==null || hex.Length%2!=0 || !Regex.IsMatch(hex,@"\A[0-9a-f]+\z"))return null;
        var res=new byte[hex.Length/2];
        for(int i=0;i<res.Length;i++)res[i]=Convert.ToByte(hex.Substring(i*2,2),16);
        return res;
    }
    internal static string Sha256Hex(string utf8){
        using(var sha=SHA256.Create())return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(utf8)));
    }
    internal static string ServerFingerprint(string pubHex){
        return Sha256Hex("kettu-pulse-s1|"+pubHex).Substring(0,32);
    }
    internal static string ClientFingerprint(string pubHex){
        return Sha256Hex("kettu-pulse-c1|"+pubHex).Substring(0,32);
    }
}

sealed class AutoIdentity {
    internal readonly byte[] PrivateKey;
    internal readonly string PublicHex;
    internal readonly string Fingerprint;
    internal AutoIdentity(byte[] priv){
        PrivateKey=X25519.Clamp(priv);
        PublicHex=X25519.Hex(X25519.PublicKey(PrivateKey));
        Fingerprint=X25519.ServerFingerprint(PublicHex);
    }
    internal string EndpointUrl { get { return PulseBridge.Origin+"/p/"+Fingerprint; } }
    internal static string AutoKeyPath(string dir,string id){return Path.Combine(dir,"auto-"+id+".bin");}
    internal static string LegacyKeyPath(string dir,string id){return Path.Combine(dir,"pair-"+id+".bin");}
    internal static string UnpairedFlagPath(string dir,string id){return Path.Combine(dir,"unpaired-"+id+".flag");}
    internal static bool IsUnpaired(string dir,string id){return File.Exists(UnpairedFlagPath(dir,id));}
    internal static bool HasLegacy(string dir,string id){return File.Exists(LegacyKeyPath(dir,id));}
    internal static AutoIdentity LoadOrCreate(string dir,string id,bool createIfMissing){
        if(String.IsNullOrEmpty(id) || IsUnpaired(dir,id))return null;
        string path=AutoKeyPath(dir,id);
        byte[] entropy=Encoding.UTF8.GetBytes("auto:"+id);
        if(File.Exists(path)){
            var enc=File.ReadAllBytes(path);
            var raw=ProtectedData.Unprotect(enc,entropy,DataProtectionScope.CurrentUser);
            if(raw.Length!=32)throw new InvalidDataException("corrupt auto key");
            return new AutoIdentity(raw);
        }
        if(!createIfMissing)return null;
        Directory.CreateDirectory(dir);
        var fresh=X25519.Clamp(X25519.RandomBytes(32));
        var protectedBytes=ProtectedData.Protect(fresh,entropy,DataProtectionScope.CurrentUser);
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllBytes(tmp,protectedBytes);
            if(File.Exists(path))File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
        return new AutoIdentity(fresh);
    }
    internal static void MarkUnpaired(string dir,string id){
        Directory.CreateDirectory(dir);
        foreach(string f in new[]{LegacyKeyPath(dir,id),AutoKeyPath(dir,id)}){
            try{if(File.Exists(f))File.Delete(f);}catch{}
        }
        File.WriteAllText(UnpairedFlagPath(dir,id),"unpaired",new UTF8Encoding(false));
    }
    internal static void ClearUnpaired(string dir,string id){
        string flag=UnpairedFlagPath(dir,id);
        if(File.Exists(flag))File.Delete(flag);
    }
}

// Defense-in-depth: verifies the local TCP peer connecting to loopback belongs to Kettu in this Windows session.
static class LoopbackPeer {
    [DllImport("iphlpapi.dll",SetLastError=true)]
    static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int af,int tableClass,uint reserved);
    const int AF_INET=2, TCP_TABLE_OWNER_PID_CONNECTIONS=4;
    [StructLayout(LayoutKind.Sequential)]
    struct TcpRow {
        public uint state, localAddr, localPort, remoteAddr, remotePort, owningPid;
    }
    static int SwapPort(uint netPort){return (int)(((netPort&0xFF)<<8)|((netPort>>8)&0xFF));}
    internal static int FindPeerPid(int clientPort,int serverPort){
        int size=0;
        GetExtendedTcpTable(IntPtr.Zero,ref size,false,AF_INET,TCP_TABLE_OWNER_PID_CONNECTIONS,0);
        if(size<=0)return -1;
        IntPtr mem=Marshal.AllocHGlobal(size);
        try{
            if(GetExtendedTcpTable(mem,ref size,false,AF_INET,TCP_TABLE_OWNER_PID_CONNECTIONS,0)!=0)return -1;
            int count=Marshal.ReadInt32(mem);
            int rowSize=Marshal.SizeOf(typeof(TcpRow));
            IntPtr ptr=IntPtr.Add(mem,4);
            uint loopback=(uint)BitConverter.ToInt32(IPAddress.Loopback.GetAddressBytes(),0);
            for(int i=0;i<count;i++){
                var row=(TcpRow)Marshal.PtrToStructure(ptr,typeof(TcpRow));
                if(row.localAddr==loopback && row.remoteAddr==loopback &&
                    SwapPort(row.localPort)==clientPort && SwapPort(row.remotePort)==serverPort)
                    return (int)row.owningPid;
                ptr=IntPtr.Add(ptr,rowSize);
            }
            return -1;
        }finally{Marshal.FreeHGlobal(mem);}
    }
    internal static bool IsKettuProcess(int clientPort,int serverPort,int sessionId){
        int pid=FindPeerPid(clientPort,serverPort);
        if(pid<=0)return false;
        try{
            using(var p=Process.GetProcessById(pid)){
                if(p.SessionId!=sessionId)return false;
                return String.Equals(p.ProcessName,"Kettu",StringComparison.OrdinalIgnoreCase);
            }
        }catch{return false;}
    }
}

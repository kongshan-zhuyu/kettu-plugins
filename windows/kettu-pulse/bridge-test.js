// Run on Windows with Node 22. Isolated ephemeral loopback port — never touches live port 49371 or real pairing.
const fs = require('node:fs'), crypto = require('node:crypto'), vm = require('node:vm'), net = require('node:net')
const { spawn, execFileSync } = require('node:child_process')
const { join } = require('node:path'), { tmpdir } = require('node:os')
const assert = require('node:assert/strict')

function getFreePort() {
  return new Promise((resolve, reject) => {
    const s = net.createServer()
    s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => p === 49371 ? reject(Error("reserved port")) : resolve(p)) })
    s.on('error', reject)
  })
}

async function main() {
  const port = await getFreePort()
  const endpoint = `http://127.0.0.1:${port}`
  const dir = fs.mkdtempSync(join(tmpdir(), 'pulse-test-'))
  const harness = join(dir, 'test.cs'), exe = join(dir, 'test.exe')
  fs.writeFileSync(harness, `
using System;
using System.IO;
class Job { public string hostId="local", sessionId="s"; public bool SummaryOnly=false; }
class Capsule { public Job job=new Job(); public Job[] others=new Job[0]; public int page=0; }
class Test {
    static void Main(string[] args){
        if (SessionTitles.Clean("a  b") != "a b" || SessionTitles.Clean("token=private") != null)
            throw new InvalidDataException("production title filter");
        int port = int.Parse(args[0]);
        string mode = args[1];
        PulseBridge link;
        if (mode == "auto") {
            var id = AutoIdentity.LoadOrCreate(args[2], "p999999999999", true);
            link = new PulseBridge(id, port);
            Console.WriteLine("fp:" + id.Fingerprint);
        } else {
            link = new PulseBridge(Console.ReadLine(), port);
        }
        link.Configure(true, true, true, true);
        link.VisibleRows(new Capsule());
        link.Start();
        Console.WriteLine("ready");
        string line;
        while((line = Console.ReadLine()) != null){
            if (line.StartsWith("peer:")) {
                var parts = line.Substring(5).Split('|');
                link.SetAutoPeer(parts[0] == "" ? null : parts[0], parts[1] == "" ? null : parts[1]);
                Console.WriteLine("ok");
            } else {
                var c = link.Current;
                var all = link.Pending;
                if (line == "card") Console.WriteLine(c == null ? "none" : c.id);
                else if (line == "count") Console.WriteLine(link.PendingCount);
                else if (line == "live") Console.WriteLine(link.IsLive ? "live" : "down");
                else if (line == "status") Console.WriteLine(link.Status);
                else if (line == "notices") Console.WriteLine(link.DrainNotices().Length);
                else if (line == "choose2") Console.WriteLine(all.Length >= 2 && link.Choose(all[1].token, "deny") && !link.Choose(all[1].token, "deny") ? "once" : "blocked");
                else if (line == "reason") Console.WriteLine(link.Find(new Job()) != null && link.Find(new Job()).Reason != null ? "ok" : "missing");
                else if (line == "remote") Console.WriteLine(link.Find(new Job{ hostId="paired" }) == null ? "ok" : "leaked");
                else if (line == "off") { link.Configure(true, false, false, false); Console.WriteLine("off"); }
                else if (line == "on") { link.Configure(true, true, true, true); Console.WriteLine("on"); }
                else Console.WriteLine(c != null && link.Choose(c.token, line) && !link.Choose(c.token, line) ? "once" : "blocked");
            }
        }
        link.Stop();
    }
}`)
  execFileSync(join(process.env.WINDIR, 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe'), [
    '/nologo', '/r:System.Numerics.dll', '/r:System.Security.dll', '/r:System.Web.Extensions.dll',
    '/out:' + exe, join(__dirname, 'PulseAuth.cs'), join(__dirname, 'PulseBridge.cs'), harness
  ], { windowsHide: true })

  const src = fs.readFileSync(join(__dirname, '../../plugins/kettu-pulse/main.js'), 'utf8')
    .replaceAll('49371', String(port))

  function makePluginRuntime(settings) {
    const listeners = {}, answers = [], statusLog = []
    let tick, lastSyncReq, lastAuthReq, reads = 0, forged = false, replyText = 'safe', snapshot, shift = 0, storageWrites = 0
    async function call(api, a, b) {
      switch (api) {
        case 'settings.get': case 'settings.secret': return settings[a]
        case 'status.set': statusLog.push(a); return null
        case 'storage.set': storageWrites++; throw Error('must never persist secret in storage')
        case 'random.bytes': return crypto.randomBytes(a).toString('hex')
        case 'crypto.sha256': return { hex: crypto.createHash('sha256').update(a.data, 'utf8').digest('hex') }
        case 'crypto.hmacSha256': return { hex: crypto.createHmac('sha256', a.key).update(a.data).digest('hex') }
        case 'sessions.list': return { sessions: [{ id: 's', title: '同名', state: 'running' }, { id: 'other', state: 'running' }] }
        case 'sessions.read': assert.equal(a.id, 's'); reads++; return { turns: [{ assistant: replyText }] }
        case 'network.fetch': {
          assert.equal(a, endpoint + '/pulse')
          const packet = JSON.parse(b.body)
          if (packet.stage === 'auth') lastAuthReq = b
          if (packet.stage === 'sync') { lastSyncReq = b; snapshot = JSON.parse(packet.body) }
          const res = await fetch(a, b)
          return { status: res.status, body: forged && packet.stage === 'sync' ? '{"body":"{}","mac":"fake"}' : await res.text() }
        }
        case 'requests.answer':
          if (a.request === 'host-expired') throw Error('no longer pending')
          answers.push(a); return a
        default: throw Error(api)
      }
    }
    vm.runInNewContext(src, {
      Date: { now: () => Date.now() + shift },
      kettu: { call, on: (name, f) => { listeners[name] = f } },
      setTimeout: f => { tick = f }
    })
    return {
      listeners, answers, statusLog,
      getTick: () => tick,
      getSync: () => lastSyncReq,
      getAuth: () => lastAuthReq,
      getSnapshot: () => snapshot,
      getReads: () => reads,
      getStorageWrites: () => storageWrites,
      setForged: v => { forged = v },
      setReply: v => { replyText = v },
      setShift: v => { shift = v }
    }
  }

  // ── Suite 1: Background Automatic Mutual Authentication (X25519 + DPAPI + status.set) ──
  const autoKeyDir = join(dir, 'keys')
  const autoChild = spawn(exe, [String(port), 'auto', autoKeyDir], { windowsHide: true, stdio: ['pipe', 'pipe', 'inherit'] })
  const autoLines = require('node:readline').createInterface({ input: autoChild.stdout })[Symbol.asyncIterator]()
  const askAuto = async s => { autoChild.stdin.write(s + '\n'); return (await autoLines.next()).value }
  try {
    const fpLine = (await autoLines.next()).value
    assert.ok(fpLine.startsWith('fp:'))
    const serverFp = fpLine.slice(3)
    assert.equal((await autoLines.next()).value, 'ready')

    // 1a. Bare endpoint without fingerprint must NOT connect (no unauthenticated first-connect key handout!)
    const autoSettings = { endpoint, preview: false, pairKey: '' }
    const rt = makePluginRuntime(autoSettings)
    await rt.getTick()()
    assert.equal(await askAuto('live'), 'down')
    assert.equal(rt.statusLog.length, 0)

    // 1b. Wrong server fingerprint must fail
    autoSettings.endpoint = `${endpoint}/p/${'0'.repeat(32)}`
    await rt.getTick()()
    assert.equal(await askAuto('live'), 'down')

    const cold = { channel: 'pulse', kind: 'permission', title: '冷启动',
      request: { kind: 'execute', id: 'cold', tool: 'Shell', command: 'echo test', paths: [] } }
    // 1c. Correct server fingerprint in URL, but desktop hasn't seen client status fp yet -> rejected
    autoSettings.endpoint = `${endpoint}/p/${serverFp}`
    rt.listeners['settings.changed']({key:'endpoint'})
    rt.setShift(-15000)
    await rt.listeners['channel.notice'](cold)
    rt.setShift(0)
    await rt.getTick()()
    assert.equal(await askAuto('live'), 'down')
    assert.ok(rt.statusLog.length >= 1)
    const m = /id:([0-9a-f]{32})/.exec(rt.statusLog[rt.statusLog.length - 1])
    assert.ok(m, 'plugin published client fingerprint via status.set')
    const clientFp = m[1]

    // 1d. Desktop reads host status.set fingerprint -> mutual X25519 auth succeeds!
    assert.equal(await askAuto(`peer:${serverFp}|${clientFp}`), 'ok')
    await rt.getTick()()
    assert.equal(await askAuto('live'), 'live')
    assert.equal(rt.getStorageWrites(), 0, 'zero secrets written to storage')

    assert.equal(await askAuto('card'), 'cold', 'cold event survives failed initial handshake')
    assert.equal(rt.answers.length, 0)
    const original = rt.getSnapshot().cards[0]
    assert.ok(original.expires - Date.now() <= 285000, 'cold delivery retains original deadline')
    await rt.listeners['channel.notice'](cold)
    await rt.getTick()()
    assert.deepEqual(rt.getSnapshot().cards[0], original, 'duplicate has same TTL and token')
    await rt.listeners['channel.notice']({ ...cold, request: { ...cold.request, command: 'echo conflict' } })
    await rt.getTick()()
    assert.equal(await askAuto('card'), 'none')
    // 1e. Replay auth & Browser Origin rejected
    await assert.rejects(fetch(endpoint + '/pulse', rt.getAuth()))
    await assert.rejects(fetch(endpoint + '/pulse', { ...rt.getSync(), headers: { ...rt.getSync().headers, Origin: 'https://evil.invalid' } }))

    // 1f. Reconnect after desktop clear / disconnect succeeds automatically without user interaction
    assert.equal(await askAuto('off'), 'off')
    assert.equal(await askAuto('on'), 'on')
    assert.equal(await askAuto('live'), 'down')
    const retry = { ...cold, request: { ...cold.request, id: 'reconnect' } }
    rt.setShift(-18000)
    await rt.listeners['channel.notice'](retry)
    rt.setShift(0)
    await rt.getTick()() // old ephemeral sessionKey rejected -> reset()
    await rt.getTick()() // fresh X25519 auth -> live!
    assert.equal(await askAuto('live'), 'live')

    assert.equal(await askAuto('card'), 'reconnect')
    await rt.listeners['channel.notice']({ ...retry, request: { ...retry.request, kind: 'edit' } })
    await rt.getTick()()
    assert.equal(await askAuto('card'), 'none')
    await askAuto('off')
    await rt.getTick()()
    await rt.getTick()()
    await rt.listeners['channel.notice']({ ...cold, request:{ ...cold.request, id:'no-titles' } })
    await rt.getTick()()
    assert.equal(rt.getSnapshot().cards.length, 0, 'disabled titles never transmit cards')
    await askAuto('on')
    await rt.getTick()()
    await rt.getTick()()
    assert.equal(await askAuto('card'), 'none', 'no revival after title opt-out')
    // 1g. Real-event notices (planLimits, error, turnEnded) + 5m TTL approval over auto-auth
    rt.listeners['session.turnEnded']({ session: { id: 's', state: 'ready' }, outcome: 'cancelled' })
    rt.listeners['channel.notice']({ channel: 'pulse', kind: 'planLimits', title: '额度预警', text: '剩余 12%' })
    await rt.listeners['channel.notice']({
      channel: 'pulse', kind: 'permission', title: '自动认证测试',
      request: { kind: 'execute', tool: 'Shell', id: 'auto-req-1', paths: ['C:\\a.ps1'], command: 'echo ok' }
    })
    await rt.getTick()()
    assert.equal(await askAuto('reason'), 'ok')
    assert.equal(await askAuto('remote'), 'ok')
    assert.equal(await askAuto('notices'), '2')
    assert.equal(await askAuto('card'), 'auto-req-1')
    const manifest = JSON.parse(fs.readFileSync(join(__dirname, '../../plugins/kettu-pulse/plugin.json'), 'utf8'))
    const settings = manifest.extensions['sh.kettu'].settings
    assert.equal(settings.length, 26)
    const pending = rt.getSnapshot().cards[0]
    for (const {key} of settings) {
      if (key === 'endpoint' || key === 'pairKey') continue
      rt.listeners['settings.changed']({key})
      await rt.getTick()()
      assert.deepEqual(rt.getSnapshot().cards, [pending], key+' preserves token and expiry')
      assert.equal(await askAuto('card'),pending.id)
    }
    const ttl = rt.getSnapshot().cards[0].expires - Date.now()
    assert.ok(ttl > 290000 && ttl <= 300500, 'expected 5m TTL')
    assert.equal(await askAuto('allow_once'), 'once')
    await rt.getTick()()
    // Ensure sync delivers decision + ack
    await rt.getTick()()
    assert.deepEqual(rt.answers.map(x => [x.request, x.decision]), [['auto-req-1', 'allow_once']])

    // 1h. Legacy pairKey present on plugin side with auto URL -> MUST NOT silently downgrade to auto-auth!
    autoSettings.pairKey = 'bad-legacy-key'
    rt.listeners['settings.changed']()
    await rt.getTick()()
    assert.equal(await askAuto('off'), 'off')
    assert.equal(await askAuto('on'), 'on')
    await rt.getTick()()
    assert.equal(await askAuto('live'), 'down')
  } finally {
    autoChild.stdin.end()
    await new Promise(r => autoChild.once('close', r))
  }

  // ── Suite 2: Legacy Manual Pairing Priority & Zero Silent Downgrade ──
  const port2 = await getFreePort()
  const endpoint2 = `http://127.0.0.1:${port2}`
  const legacySecret = crypto.randomBytes(32).toString('hex')
  const legacyChild = spawn(exe, [String(port2), 'legacy'], { windowsHide: true, stdio: ['pipe', 'pipe', 'inherit'] })
  const legacyLines = require('node:readline').createInterface({ input: legacyChild.stdout })[Symbol.asyncIterator]()
  const askLeg = async s => { legacyChild.stdin.write(s + '\n'); return (await legacyLines.next()).value }
  try {
    assert.equal(await askLeg(legacySecret), 'ready')
    const src2 = fs.readFileSync(join(__dirname, '../../plugins/kettu-pulse/main.js'), 'utf8')
      .replaceAll('49371', String(port2))
    const legSettings = { endpoint: endpoint2, preview: false, pairKey: legacySecret }
    const listeners = {}, answers = []
    let duringSync, offline=false
    let tick, sync, forged = false, replyText = 'safe', snapshot, shift = 0, reads = 0
    vm.runInNewContext(src2, {
      Date: { now: () => Date.now() + shift },
      kettu: {
        on: (n, f) => { listeners[n] = f },
        call: async (api, a, b) => {
          switch (api) {
            case 'settings.get': case 'settings.secret': return legSettings[a]
            case 'random.bytes': return crypto.randomBytes(a).toString('hex')
            case 'crypto.sha256': return { hex: crypto.createHash('sha256').update(a.data, 'utf8').digest('hex') }
            case 'crypto.hmacSha256': return { hex: crypto.createHmac('sha256', a.key).update(a.data).digest('hex') }
            case 'sessions.list': return { sessions: [{ id: 's', title: '同名', state: 'running' }] }
            case 'sessions.read': reads++; return { turns: [{ assistant: replyText }] }
            case 'network.fetch': {
              const packet = JSON.parse(b.body)
              if (packet.stage === 'sync') { sync = b; snapshot = JSON.parse(packet.body) }
              assert.equal(a,endpoint2+'/pulse')
              if (offline) throw Error('simulated disconnect')
              const res = await fetch(a, b)
              if (packet.stage === 'sync' && duringSync) {
                const hook=duringSync
                duringSync=null
                await hook()
              }
              return { status: res.status, body: forged && packet.stage === 'sync' ? '{"body":"{}","mac":"fake"}' : await res.text() }
            }
            case 'requests.answer':
              if (a.request === 'host-expired') throw Error('no longer pending')
              answers.push(a); return a
            default: throw Error(api)
          }
        }
      },
      setTimeout: f => { tick = f }
    })
    const notice = (id, command = 'echo 你好', title = '同名') => listeners['channel.notice']({
      channel: 'pulse', kind: 'permission', title,
      request: { kind: 'execute', tool: 'Shell', id, paths: [], command }
    })
    await notice('legacy-cold')
    await tick()
    assert.equal(await askLeg('card'), 'legacy-cold')
    await notice('legacy-cold', 'echo conflict')
    await tick()
    assert.equal(await askLeg('live'), 'live')
    await assert.rejects(fetch(endpoint2 + '/pulse', sync))
    await notice('bad', 'echo …')
    await notice('line', 'echo first\necho second')
    await notice('oversize', 'a'.repeat(2049))
    await listeners['channel.notice']({channel:'pulse',kind:'permission',title:'无转达请求'})
    await listeners['channel.notice']({channel:'pulse',kind:'permission',title:'编辑',
      request:{kind:'edit',id:'file',tool:'Edit',paths:[],command:'echo test'}})
    await notice('conflict'); await notice('conflict', 'echo changed')
    await notice('one'); await notice('two')
    await tick()
    assert.equal(await askLeg('count'), '2')
    assert.equal(await askLeg('choose2'), 'once')
    await tick(); await tick()
    assert.equal(await askLeg('card'), 'one')
    assert.equal(await askLeg('allow_once'), 'once')
    await tick(); await tick()
    assert.deepEqual(answers.map(x => [x.request, x.decision]), [['two', 'deny'], ['one', 'allow_once']])
    legSettings.preview = true; replyText = 'token=private'
    await tick(); assert.equal(reads, 1); assert.equal(snapshot.sessions[0].preview, '')
    await notice('host-expired'); await tick()
    assert.equal(reads, 1, 'preview read skipped during approval handshake')
    assert.equal(await askLeg('card'), 'host-expired')
    listeners['settings.changed']({key:'preview'})
    await tick()
    assert.equal(await askLeg('card'), 'host-expired', 'preview preference cannot erase approval')
    assert.equal(await askLeg('deny'), 'once')
    await tick(); await tick()
    assert.equal(snapshot.result.ok, false)
    await notice('expired'); await tick()
    shift = 301000; await tick(); shift = 0; await tick()
    assert.equal(await askLeg('card'), 'none')
    await notice('expired'); await tick()
    assert.equal(await askLeg('card'), 'none', 'expired ID cannot restart its deadline')
    await notice('third'); await tick(); assert.equal(await askLeg('allow_once'), 'once')
    forged = true; await tick(); forged = false; await tick()
    assert.equal(answers.length, 2)
    await notice('after-fault')
    shift = 13000
    await tick()
    shift = 0
    await tick()
    // Desktop withholds further choices until its acknowledgement timeout.
    assert.equal(await askLeg('card'), 'none')
    assert.deepEqual(snapshot.cards.map(c => c.id), ['third', 'after-fault'])
    await notice('third','changed'); await notice('after-fault','changed')
    await notice('one'); await notice('two'); await tick()
    assert.equal(await askLeg('count'), '0', 'answered IDs cannot return')
    await new Promise(resolve => setTimeout(resolve,5100))
    await tick()
    await Promise.all(Array.from({length:9},(_,i)=>notice('burst-'+i)))
    shift = 13000; await tick(); shift = 0; await tick()
    assert.equal(await askLeg('count'), '8')
    assert.equal(await askLeg('deny'), 'once')
    await tick(); await tick()
    assert.deepEqual(snapshot.cards.map(c=>c.id),Array.from({length:8},(_,i)=>'burst-'+(i+1)))
    await notice('burst-8'); await tick()
    assert.equal(await askLeg('count'), '8')
    listeners['settings.changed']({key:'pairKey'})
    await notice('burst-8'); await tick()
    assert.equal(await askLeg('count'), '0', 'pairing reset retires the entire previous queue')
    // Whitespace and sensitive titles must not consume the first wire batch.
    // Unicode format marks pass the JS subset but are rejected by the real .NET cleaner.
    for (const [prefix,title] of [['spaces','任务  标题'],['secret','token=private'],['format','a\u2060b']]) {
      for (let i=0;i<8;i++) await notice(prefix+i,'echo safe',title)
      await notice(prefix+'9')
      await tick()
      if (prefix==='format') {
        assert.equal(snapshot.cards.length,8)
        assert.equal(await askLeg('count'),'0')
        // Simulate a fresh notification arriving between batches.
        await notice('format10')
        await tick()
        assert.deepEqual(snapshot.cards.map(c=>c.id),['format9','format10'])
        await notice('format10','changed'); await tick()
      }
      assert.equal(await askLeg('card'),prefix+'9')
      assert.equal(await askLeg('count'),'1')
      await notice(prefix+'9','changed')
    }
    await notice('survivor')
    await tick()
    const saved = snapshot.cards[0]
    await notice('survivor')
    duringSync=()=>listeners['settings.changed']({key:'opacity'})
    await tick()
    assert.deepEqual(snapshot.cards,[saved])
    assert.equal(await askLeg('deny'),'once')
    duringSync=()=>listeners['settings.changed']({key:'showPlan'})
    await tick(); await tick()
    assert.equal(answers.filter(x=>x.request==='survivor').length,1)
    await notice('survivor'); await tick()
    assert.equal(await askLeg('count'),'0')
    shift = -15000
    for(let i=0;i<65;i++)await notice('full-'+i)
    shift = 0
    for(let i=0;i<64;i++)await notice('full-'+i,'changed')
    await notice('full-64'); await tick()
    assert.equal(await askLeg('card'), 'full-64', 'overflow retry claims free capacity')
    assert.ok(snapshot.cards[0].expires <= Date.now()+285000, 'overflow retry retains original expiry')
    await notice('full-64','changed')
    await notice('before-gap')
    await tick()
    const retained = snapshot.cards[0]
    offline=true
    shift = 18000
    await tick()
    listeners['settings.changed']({key:'size'})
    listeners['settings.changed']({key:'opacity'})
    listeners['settings.changed']({key:'showPlan'})
    offline=false
    shift = 0
    await tick()
    assert.deepEqual(snapshot.cards[0],retained,'pending request survives a handshake gap unchanged')
    await notice('before-gap','changed')
    for(let i=0;i<4096;i++){
      await notice('long-'+i)
      await notice('long-'+i,'conflict')
    }
    await notice('one'); await notice('expired'); await notice('new-after-4096'); await tick()
    assert.deepEqual(snapshot.cards.map(c=>c.id),['new-after-4096'])
    legSettings.pairKey=crypto.randomBytes(32).toString('hex')
    await tick()
    legSettings.pairKey=legacySecret
    await tick();await tick()
    assert.equal(await askLeg('count'),'0','silent pair change cannot carry over cards')
    await notice('reset-in-flight'); await tick()
    assert.equal(await askLeg('deny'),'once')
    duringSync=()=>listeners['settings.changed']({key:'endpoint'})
    await tick(); await tick()
    assert.ok(!answers.some(x=>x.request==='reset-in-flight'))
    assert.equal(snapshot.cards.length,0)
    assert.equal(answers.length, 4)
  } finally {
    legacyChild.stdin.end()
    await new Promise(r => legacyChild.once('close', r))
  }

  fs.rmSync(dir, { recursive: true, force: true })
  console.log('PASS isolated auto X25519 mutual auth, reconnect, impersonation/wrong-fp rejection, legacy priority & no-downgrade, replay, origin, privacy, notices, 5m TTL, one-shot decisions, queue overflow, 4096+ IDs, all 26 settings, in-flight resets, real title rejection and ninth-card delivery')
}

main().catch(e => { console.error(e); process.exitCode = 1 })

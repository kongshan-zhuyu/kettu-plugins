// Kettu API 1. Legacy manual pairKey takes priority (no silent downgrade).
// Automatic mode uses RFC 7748 X25519 mutual auth with pinned desktop fingerprint in endpoint URL
// and ephemeral in-memory client identity published via host-scoped status.set.
const origin = 'http://127.0.0.1:49371'
const autoUrlRe = /^http:\/\/127\.0\.0\.1:49371\/p\/([0-9a-f]{32})\/?$/
const cardTtl = 300000
// Keep only eight cards on the wire. Overflow retains a fingerprint and the
// original deadline so a retry can claim a free slot without resetting its TTL.
const batchSize = 8, queueLimit = 64, retryLimit = 256
const call = (...args) => kettu.call(...args)
const cards = new Map(), retries = new Map(), events = new Map(), notices = []
let pairing = null, scope = 0
// Runtime-only, non-rotating Bloom filter: never evict a retired ID to admit
// another one. A collision fails closed. Eight 24-bit indexes from SHA-256.
const history = new Uint8Array(1 << 21)
function rememberId(digest) {
  let known = true
  for (let i = 0; i < 48; i += 6) {
    const bit = parseInt(digest.slice(i, i + 6), 16)
    const mask = 1 << (bit & 7)
    if (!(history[bit >>> 3] & mask)) known = false
    history[bit >>> 3] |= mask
  }
  return known
}
function clearRequests() {
  scope++
  cards.clear()
  retries.clear()
}
let epoch = 0, onlineUntil = 0, result = null
let clientPriv = null, clientPub = null, clientFp = null, publishedFp = null
let sessionKey = null, sessionFp = null

// Standard RFC 7748 X25519 over GF(2^255 - 19) using ES2020 BigInt.
const P = (1n << 255n) - 19n, A24 = 121665n
const BASE = new Uint8Array(32); BASE[0] = 9
const mod = x => ((x % P) + P) % P
function powMod(base, exp) {
  let r = 1n, b = mod(base), e = exp
  while (e > 0n) { if (e & 1n) r = (r * b) % P; b = (b * b) % P; e >>= 1n }
  return r
}
function hexToBytes(hex) {
  if (typeof hex !== 'string' || hex.length !== 64 || !/^[0-9a-f]{64}$/.test(hex)) return null
  const out = new Uint8Array(32)
  for (let i = 0; i < 32; i++) out[i] = parseInt(hex.slice(i * 2, i * 2 + 2), 16)
  return out
}
function bytesToHex(b) {
  let s = ''
  for (let i = 0; i < b.length; i++) s += b[i].toString(16).padStart(2, '0')
  return s
}
function clamp(b) {
  const k = new Uint8Array(b); k[0] &= 248; k[31] &= 127; k[31] |= 64; return k
}
function x25519(scalarBytes, uBytes) {
  const k = clamp(scalarBytes)
  const ub = new Uint8Array(uBytes); ub[31] &= 127
  let u = 0n
  for (let i = 31; i >= 0; i--) u = (u << 8n) | BigInt(ub[i])
  u %= P
  let x1 = u, x2 = 1n, z2 = 0n, x3 = u, z3 = 1n, swap = 0
  for (let t = 254; t >= 0; t--) {
    const kt = (k[t >> 3] >> (t & 7)) & 1
    swap ^= kt
    if (swap) { [x2, x3] = [x3, x2]; [z2, z3] = [z3, z2] }
    swap = kt
    const a = mod(x2 + z2), aa = (a * a) % P
    const b = mod(x2 - z2), bb = (b * b) % P
    const e = mod(aa - bb)
    const c = mod(x3 + z3), d = mod(x3 - z3)
    const da = (d * a) % P, cb = (c * b) % P
    const s1 = mod(da + cb), s2 = mod(da - cb)
    x3 = (s1 * s1) % P
    z3 = (x1 * ((s2 * s2) % P)) % P
    x2 = (aa * bb) % P
    z2 = (e * mod(aa + (A24 * e) % P)) % P
  }
  if (swap) { [x2, x3] = [x3, x2]; [z2, z3] = [z3, z2] }
  let res = (x2 * powMod(z2, P - 2n)) % P
  const out = new Uint8Array(32)
  for (let i = 0; i < 32; i++) { out[i] = Number(res & 255n); res >>= 8n }
  return out
}
function isAllZero(b) { let v = 0; for (let i = 0; i < b.length; i++) v |= b[i]; return v === 0 }
async function sha256Hex(data) { return (await call('crypto.sha256', { data })).hex }

function reset(transient = false) {
  epoch++
  if (!transient) {
    clearRequests()
    pairing = null
  }
  notices.length = 0
  onlineUntil = 0
  result = null
  sessionKey = null
  sessionFp = null
}
// These settings cannot change the peer or grant approval rights. Keep
// unknown changes fail-closed, including changes to the authentication scope.
const displayKeys = new Set([
  'preview', 'style', 'size', 'capsuleMode', 'capsuleMotion', 'bandBrightness', 'flowSpeed',
  'opacity', 'bottom', 'align', 'monitor', 'hoverExpand', 'collapseSeconds', 'hideIdle',
  'hideFullscreen', 'onlyAlerts', 'notifyWaiting', 'notifyEnd', 'sound', 'showModel',
  'showDuration', 'showPlan', 'showSessions', 'showSource'
])
kettu.on('settings.changed', change => {
  if (change && displayKeys.has(change.key)) return
  reset()
})

function pushNotice(item) {
  if (Date.now() >= onlineUntil) return
  notices.push(item)
  if (notices.length > 8) notices.shift()
}
for (const name of ['started', 'needsUser', 'toolFinished', 'turnEnded']) {
  kettu.on('session.' + name, ({ session, outcome, reason }) => {
    const now = Date.now()
    events.delete(session.id)
    events.set(session.id, {
      id: session.id, at: now, state: reason || session.state,
      outcome: name === 'turnEnded' ? outcome : null
    })
    if (events.size > 64) events.delete(events.keys().next().value)
    if (name === 'turnEnded') {
      pushNotice({
        id: 'turn-' + session.id + '-' + now,
        sessionId: session.id,
        kind: outcome === 'error' ? 'error' : 'done',
        title: '',
        body: typeof outcome === 'string' ? outcome : 'end_turn',
        at: now
      })
    }
  })
}

// Never infer session ownership from another event, a matching name or timing.
function complete(s, max) {
  return typeof s === 'string' && s.trim() && s.length <= max &&
    !/[\x00-\x1f\x7f-\x9f\u200b-\u200f\u2028-\u202e\u2066-\u2069\ufeff…]|\.\.\.$/.test(s)
}
// Match the desktop's exact-title requirement. Never rewrite a request
// label to make it pass. The receiver remains authoritative for Unicode.
function approvalTitle(s) {
  return complete(s, 200) && !s.includes('\u00ad') && s === s.trim().replace(/\s+/g, ' ') &&
    !/https?:\/\/|[a-z]:[\\/]|\\\\|[\w.+-]+@[\w.-]+\.|(?:sk-|ghp_|github_pat_)[a-z0-9_-]{8,}|(?:token|secret|password|api[_-]?key)\s*[:=]|bearer\s+/i.test(s)
}
function redact(s) {
  if (typeof s !== 'string' || !s || /sk-|ghp_|github_pat_|access[-_ ]?key|credential|authorization|cookie|password|token|secret|api[-_ ]?key|bearer|private key|密码|密钥|验证码|口令|:\/\/|[\\/@]|[a-z0-9_=-]{16,}|\d{5}/i.test(s)) return ''
  return s.replace(/[\s\x00-\x1f\u200b-\u200f\u202a-\u202e\u2066-\u2069]+/g, ' ').trim().slice(0, 64)
}
kettu.on('channel.notice', async n => {
  if (n.channel !== 'pulse') return
  const now = Date.now()
  if (n.kind === 'planLimits' || n.kind === 'error' || n.kind === 'turnEnded') {
    const kind = n.kind === 'planLimits' ? 'limit' : n.kind === 'error' ? 'error' : 'done'
    pushNotice({
      id: kind + '-' + now + '-' + notices.length,
      sessionId: '',
      kind,
      title: redact(n.title) || (kind === 'limit' ? '模型额度预警' : kind === 'error' ? '执行出错' : '本轮已完成'),
      body: redact(n.text),
      at: now
    })
    return
  }
  const r = n.request
  if (n.kind !== 'permission' || !r || !complete(r.id, 200)) return
  const valid = r.kind === 'execute' && approvalTitle(n.title) && complete(r.tool, 200) &&
    complete(r.command, 2048) && Array.isArray(r.paths) && r.paths.length <= 8 && r.paths.every(p => complete(p, 256))
  const generation = scope
  const id = r.id
  const fields = valid && { id, title: n.title, tool: r.tool, command: r.command, paths: r.paths.slice() }
  // Invalidate a conflicting live card synchronously, before any pending
  // exchange can consume a decision for its old contents.
  function duplicate() {
    const previous = cards.get(id)
    if (!previous) return false
    if (!valid || previous.tool !== fields.tool || previous.title !== fields.title || previous.command !== fields.command ||
        JSON.stringify(previous.paths) !== JSON.stringify(fields.paths)) cards.delete(id)
    return true
  }
  pruneCards(now)
  if (duplicate()) return
  const digest = await sha256Hex('pulse-id|' + id)
  const known = rememberId(digest)
  if (generation !== scope) return
  pruneCards(Date.now())
  if (duplicate()) return
  const retry = retries.get(id)
  if (known && !retry) return
  if (!valid) { retries.delete(id); return }
  const expires = retry ? retry.expires : now + cardTtl
  if (Date.now() >= expires || Date.now() < expires - cardTtl) return
  if (!retry && cards.size >= queueLimit) {
    if (retries.size < retryLimit) {
      const fingerprint = sha256Hex(JSON.stringify(fields)).catch(() => null)
      retries.set(id, { expires, fingerprint })
    }
    return
  }
  if (retry) {
    const fingerprint = await retry.fingerprint
    const matches = fingerprint && fingerprint === await sha256Hex(JSON.stringify(fields))
    if (retries.get(id) !== retry) return
    if (!matches || Date.now() >= expires) { retries.delete(id); return }
    if (cards.size >= queueLimit) return
    retries.delete(id)
  }
  const card = { ...fields, expires, token: null }
  cards.set(id, card)
  try { card.token = await call('random.bytes', 24) }
  catch { if (cards.get(id) === card) cards.delete(id) }
})

async function rows(show, preview, visible) {
  const now = Date.now()
  for (const [id, e] of events) if (now - e.at > 60000) events.delete(id)
  const list = [...events.values()].reverse().map(e => ({ ...e }))
  if (!show || !visible.length) return list
  const { sessions } = await call('sessions.list', { limit: 20 })
  for (const s of sessions) {
    if (!visible.includes(s.id)) continue
    let row = list.find(e => e.id === s.id)
    if (!row && ['running', 'awaiting_permission', 'starting'].includes(s.state)) {
      row = { id: s.id, state: s.state }
      list.push(row)
    }
    if (!row) continue
    row.title = s.title
    if (preview) {
      if (await call('settings.get', 'preview') !== true) throw Error()
      const { turns } = await call('sessions.read', { id: s.id, limit: 1 })
      row.preview = redact(turns[0]?.assistant)
    }
  }
  return list
}

async function ensureClientIdentity() {
  if (!clientPriv) {
    const raw = hexToBytes(await call('random.bytes', 32))
    if (!raw) throw Error('rng')
    clientPriv = clamp(raw)
    clientPub = bytesToHex(x25519(clientPriv, BASE))
    clientFp = (await sha256Hex('kettu-pulse-c1|' + clientPub)).slice(0, 32)
  }
  if (publishedFp !== clientFp) {
    await call('status.set', 'Windows Pulse · id:' + clientFp)
    publishedFp = clientFp
  }
}

async function autoAuth(pinnedFp, generation) {
  await ensureClientIdentity()
  const ephPriv = clamp(hexToBytes(await call('random.bytes', 32)))
  const ephPub = bytesToHex(x25519(ephPriv, BASE))
  const nonce = await call('random.bytes', 24)
  const body = JSON.stringify({ at: Date.now(), pub: clientPub, eph: ephPub })
  if (generation !== epoch) throw Error()
  const res = await call('network.fetch', origin + '/pulse', {
    method: 'POST', timeoutMs: 2000,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ stage: 'auth', nonce, body, mac: '' })
  })
  if (res.status !== 200 || generation !== epoch) throw Error()
  const packet = JSON.parse(res.body)
  const srv = JSON.parse(packet.body)
  if (!/^[a-f0-9]{48}$/.test(srv.challenge) || Math.abs(srv.at - Date.now()) > 4000) throw Error()
  const srvPubBytes = hexToBytes(srv.pub), srvEphBytes = hexToBytes(srv.eph)
  if (!srvPubBytes || !srvEphBytes) throw Error()
  const actualFp = (await sha256Hex('kettu-pulse-s1|' + srv.pub)).slice(0, 32)
  if (actualFp !== pinnedFp) throw Error('server fp mismatch')
  const dh1 = x25519(ephPriv, srvEphBytes)
  const dh2 = x25519(ephPriv, srvPubBytes)
  const dh3 = x25519(clientPriv, srvEphBytes)
  if (isAllZero(dh1) || isAllZero(dh2) || isAllZero(dh3)) throw Error('weak dh')
  const transcript = 'kettu-pulse-auth-v2|' + pinnedFp + '|' + clientFp + '|' + nonce + '|' +
    srv.challenge + '|' + srv.pub + '|' + clientPub + '|' + ephPub + '|' + srv.eph + '|' + srv.at
  const ikm = bytesToHex(dh1) + bytesToHex(dh2) + bytesToHex(dh3)
  const derived = (await call('crypto.hmacSha256', { key: ikm, data: 'key|' + transcript })).hex
  const expectedMac = (await call('crypto.hmacSha256', { key: derived, data: 'srv|' + transcript })).hex
  if (packet.mac !== expectedMac || generation !== epoch) throw Error('server mac mismatch')
  sessionKey = derived
  sessionFp = pinnedFp
  return derived
}

async function exchange() {
  const generation = epoch
  const rawUrl = await call('settings.get', 'endpoint')
  const url = typeof rawUrl === 'string' ? rawUrl.trim() : ''
  const rawPairKey = await call('settings.secret', 'pairKey')
  const hasManualKey = typeof rawPairKey === 'string' && rawPairKey.length > 0

  if (generation !== epoch) return
  const identity = hasManualKey ? await sha256Hex('manual|' + rawPairKey) : url
  if (generation !== epoch) return
  if (pairing !== null && pairing !== identity) return reset()
  pairing = identity
  let key = null
  if (hasManualKey) {
    // Legacy manual pairing takes strict priority — never silently downgrade to auto-auth.
    if (url !== origin && url !== origin + '/') return reset()
    if (!/^[0-9a-f]{64}$/.test(rawPairKey)) return reset()
    key = rawPairKey
  } else {
    const match = autoUrlRe.exec(url)
    if (!match) return reset()
    const pinnedFp = match[1]
    if (!sessionKey || sessionFp !== pinnedFp) {
      key = await autoAuth(pinnedFp, generation)
    } else {
      key = sessionKey
    }
  }

  const nonce = await call('random.bytes', 24)
  const sign = async data => (await call('crypto.hmacSha256', { key, data })).hex
  async function post(stage, value) {
    const body = JSON.stringify(value)
    const prefix = stage + '|' + nonce + '|'
    const mac = await sign('in|' + prefix + body)
    if (generation !== epoch) throw Error()
    const res = await call('network.fetch', origin + '/pulse', {
      method: 'POST', timeoutMs: 2000,
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ stage, nonce, body, mac })
    })
    if (res.status !== 200) throw Error()
    const packet = JSON.parse(res.body)
    if (packet.mac !== await sign('out|' + prefix + packet.body) || generation !== epoch) throw Error()
    return JSON.parse(packet.body)
  }
  const hello = await post('hello', { at: Date.now() })
  if (!/^[a-f0-9]{48}$/.test(hello.challenge) || Math.abs(hello.at - Date.now()) > 4000) throw Error()
  if (generation !== epoch) throw Error()
  if (hello.titles !== true) clearRequests()
  // Optional session previews must not consume the short approval handshake or abort delivery.
  let sessions
  if (!cards.size && !result) {
    try {
      const preview = hello.show && await call('settings.get', 'preview') === true
      sessions = await rows(hello.show, preview, hello.visible)
    } catch { sessions = await rows(false, false, []) }
  } else sessions = await rows(false, false, [])
  pruneCards(Date.now())
  const freshNotices = notices.filter(n => Date.now() - n.at <= 15000)
  if (generation !== epoch || Math.abs(hello.at - Date.now()) > 3500) throw Error()
  const sent = hello.titles === true ? [...cards.values()].filter(c => c.token).slice(0, batchSize) : []
  const reply = await post('sync', { challenge: hello.challenge, sessions, cards: sent, notices: freshNotices, result })
  if (generation !== epoch || reply.challenge !== hello.challenge || Math.abs(hello.at - Date.now()) > 4000) throw Error()
  result = null
  notices.length = 0
  onlineUntil = hello.titles === true ? Date.now() + 3500 : 0
  if (Array.isArray(reply.rejected)) {
    for (const card of sent) {
      if (reply.rejected.includes(card.token) && cards.get(card.id) === card) cards.delete(card.id)
    }
  }
  if (!reply.token) return
  const c = sent.find(x => x.token === reply.token)
  if (!c || cards.get(c.id) !== c || !['allow_once', 'deny'].includes(reply.decision) ||
      generation !== epoch || Date.now() >= c.expires || Date.now() >= onlineUntil) return
  cards.delete(c.id)
  let ok = false
  try {
    const ack = await call('requests.answer', { request: c.id, decision: reply.decision, from: 'Windows Pulse' })
    ok = ack.request === c.id && ack.decision === reply.decision
  } catch {}
  if (epoch === generation) result = { token: c.token, ok }
}

function pruneCards(now) {
  for (const queue of [cards, retries]) {
    for (const [id, c] of queue) {
      if (now >= c.expires || now < c.expires - cardTtl) queue.delete(id)
    }
  }
}
async function tick() {
  const now = Date.now()
  if (onlineUntil && onlineUntil <= now) {
    reset(true)
  }
  pruneCards(now)
  const generation = epoch
  try { await exchange() } catch { if (epoch === generation) reset(true) }
  setTimeout(tick, 1200)
}
setTimeout(tick, 100)

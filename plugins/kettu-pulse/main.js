// Kettu API 1 · kettu-pulse-stdio-v1. Kettu owns process startup and JSON framing.
const call = (...args) => kettu.call(...args)
const origins = ['user', 'bot_main', 'bot_work', 'subagent', 'task', 'routine']
const defaults = {
  style: 'pill', size: 'normal', capsuleMode: 'classic', capsuleMotion: true,
  bandBrightness: '100', flowSpeed: '100', opacity: '100', bottom: false,
  align: 'center', monitor: 'primary', hoverExpand: true, collapseSeconds: '6',
  hideIdle: true, hideFullscreen: false, onlyAlerts: false, notifyWaiting: true,
  notifyEnd: true, sound: false, showModel: true, showDuration: true,
  showPlan: true, showSessions: true, showSource: true, showTitles: false, preview: false
}

async function optional(name, ...args) {
  try { return await call(name, ...args) } catch { return null }
}

async function readSettings() {
  const settings = { ...defaults }
  await Promise.all(Object.keys(defaults).map(async key => {
    const value = await optional('settings.get', key)
    if (typeof value === typeof defaults[key]) settings[key] = value
  }))
  return settings
}

const notices = [], recentDone = []
let previousOwner
let previews = new Map()
let sequence = 0
function recordEnd({ session, outcome }) {
  const endedAt = session.lastTurn?.endedAt ?? Date.now()
  // Archiving a parent can remove the whole chain before the next list call.
  const bot = previousOwner?.(session.id, session.origin, session.parentId)
  recentDone.unshift({
    id: 'turn-' + endedAt + '-' + ++sequence, sessionId: session.id,
    origin: session.origin, parentId: session.parentId, title: session.title || '',
    outcome, endedAt, botId: bot?.id ?? null, botName: bot?.name ?? ''
  })
  if (recentDone.length > 12) recentDone.pop()
}

function groupByBot(bots, sessions) {
  const owners = new Map(bots.filter(b => b.sessionId).map(b => [b.sessionId, b]))
  const parents = new Map(sessions.map(s => [s.id, s.parentId]))
  return (id, origin, parentId) => {
    if (origin === 'bot_main') return owners.get(id)
    if (origin !== 'bot_work' && origin !== 'subagent') return
    const visited = new Set([id])
    while (parentId && !visited.has(parentId)) {
      if (owners.has(parentId)) return owners.get(parentId)
      visited.add(parentId)
      parentId = parents.get(parentId)
    }
  }
}

async function snapshot(settings, generation) {
  const [list, workspace, machines] = await Promise.all([
    optional('sessions.list', { origins, limit: 50 }),
    optional('workspace.bots'),
    optional('remote.hosts.list')
  ])
  const source = (list?.sessions || []).slice(0, 50)
  const bots = (workspace?.bots || []).map(b => ({
    id: b.id, name: b.name, handle: b.handle, agent: b.agent, state: b.state,
    working: b.working, needsUser: b.needsUser, sessionId: b.sessionId ?? null
  }))
  const hosts = (machines || []).map(h => ({
    id: h.id, name: h.name, platform: h.platform, online: h.online, isSelf: !!h.isSelf
  }))
  // SessionInfo in 0.1.98 describes sessions on this host and has no host fields.
  if (!hosts.some(h => h.isSelf)) {
    hosts.unshift({ id: 'local', name: '本机', platform: 'win32', online: true, isSelf: true })
  }
  const self = hosts.find(h => h.isSelf)
  const owner = groupByBot(bots, source)
  const visible = text => settings.showTitles && typeof text === 'string' ? text : ''
  const sessions = source.map(s => {
    const { plan, activity } = s
    const host = hosts.find(h => h.id === s.hostId)
    return {
      id: s.id, title: visible(s.title), origin: s.origin, parentId: s.parentId ?? null,
      botId: owner(s.id, s.origin, s.parentId)?.id ?? null, projectName: s.projectName ?? null,
      agent: s.agent, model: s.model ?? null, state: s.state, doing: s.doing ?? null,
      attention: s.attention ?? 'none', waiting: s.waiting ?? 0,
      plan: plan ? { done: plan.done, total: plan.total, current: plan.current ?? null, step: visible(plan.step) } : null,
      activity: activity ? { kind: activity.kind, title: visible(activity.title), detail: visible(activity.detail) } : null,
      preview: '', turnStartedAt: s.turnStartedAt ?? null, updatedAt: s.updatedAt,
      hostId: s.hostId ?? self.id, hostName: s.hostName ?? host?.name ?? (s.hostId ? '' : self.name)
    }
  })
  const nextPreviews = new Map()
  if (settings.showTitles && settings.preview) {
    // Bound simultaneous reads. A settings change also cancels the remaining batches.
    for (let i = 0; i < sessions.length && generation === epoch; i += 4) {
      await Promise.all(sessions.slice(i, i + 4).map(async (row, offset) => {
        // Reuse only filtered text for unchanged, finished turns in this list.
        const endedAt = source[i + offset].lastTurn?.endedAt
        const cached = previews.get(row.id)
        if (endedAt && cached?.endedAt === endedAt && cached.updatedAt === row.updatedAt) {
          row.preview = cached.text
          nextPreviews.set(row.id, cached)
        } else {
          const result = await optional('sessions.read', { id: row.id, limit: 1 })
          row.preview = redact(result?.turns?.[0]?.assistant)
          if (endedAt && result) nextPreviews.set(row.id, { endedAt, updatedAt: row.updatedAt, text: row.preview })
        }
      }))
    }
  }
  if (generation !== epoch) return
  previews = nextPreviews
  previousOwner = owner
  const done = recentDone.map(item => {
    const bot = owner(item.sessionId, item.origin, item.parentId)
    if (bot) {
      item.botId = bot.id
      item.botName = bot.name
    }
    const { id, sessionId, botId, botName, title, outcome, endedAt } = item
    return { id, sessionId, botId, botName, title: visible(title), outcome, endedAt }
  })
  const at = Date.now()
  pruneCards(at)
  const approvals = settings.showTitles
    ? [...cards.values()].filter(c => c.token).slice(0, batchSize) : []
  const alerts = notices.filter(n => at >= n.at && at - n.at <= 15000).map(n => ({
    id: n.id, kind: n.kind, title: visible(n.title) || n.fallback, body: visible(n.body), at: n.at
  }))
  return { type: 'sync', protocol: 1, at, settings, bots, sessions, recentDone: done, approvals, notices: alerts, hosts }
}

const cardTtl = 300000
// Keep only eight cards on the wire. Overflow retains a fingerprint and the
// original deadline so a retry can claim a free slot without resetting its TTL.
const batchSize = 8, queueLimit = 64, retryLimit = 256
const cards = new Map(), retries = new Map()
let scope = 0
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
const sensitive = /(?:sk-|ghp_|github_pat_)[a-z0-9_-]{8,}|(?:token|secret|password|api[_-]?key|access[_-]?key|authorization|cookie|密码|密钥)\s*["']?\s*[:=]|bearer\s+|-----BEGIN .*PRIVATE KEY|--(?:password|token|secret|api-key)\s+/i
function complete(s, max) {
  return typeof s === 'string' && s.trim() && s.length <= max &&
    !/[\p{Cc}\p{Cf}\p{Cs}\u2028\u2029…]|\.\.\.\s*$/u.test(s) && !sensitive.test(s)
}
function approvalTitle(s) {
  return complete(s, 200) && s === s.trim().replace(/\s+/g, ' ') &&
    !/https?:\/\/|[a-z]:[\\/]|\\\\|[\w.+-]+@[\w.-]+\./i.test(s)
}
function redact(s) {
  if (typeof s !== 'string' || !s || /sk-|ghp_|github_pat_|access[-_ ]?key|credential|authorization|cookie|password|token|secret|api[-_ ]?key|bearer|private key|密码|密钥|验证码|口令|:\/\/|[\\/@]|[a-z0-9_=-]{16,}|\d{5}/i.test(s)) return ''
  return s.replace(/[\s\x00-\x1f\u200b-\u200f\u202a-\u202e\u2066-\u2069]+/g, ' ').trim().slice(0, 64)
}
async function sha256Hex(data) {
  const digest = (await call('crypto.sha256', { data })).hex
  if (!/^[0-9a-f]{64}$/.test(digest)) throw Error('Invalid digest')
  return digest
}

function expired(expiresAt, now) {
  return now >= expiresAt || now < expiresAt - cardTtl
}
function pruneCards(now) {
  for (const queue of [cards, retries]) {
    for (const [id, c] of queue) if (expired(c.expiresAt, now)) queue.delete(id)
  }
}

// Never associate a request with a session by title, activity or timing.
async function queueRequest(n) {
  const r = n.request
  if (!r || !complete(r.id, 200)) return
  const now = Date.now(), id = r.id, generation = scope
  const valid = r.kind === 'execute' && approvalTitle(n.title) && complete(r.tool, 200) &&
    complete(r.command, 2048) && Array.isArray(r.paths) && r.paths.length <= 8 &&
    r.paths.every(p => complete(p, 256))
  const fields = valid && {
    id, title: n.title, tool: r.tool, kind: r.kind, command: r.command,
    paths: r.paths.slice(), verifiedSession: false, sessionId: null
  }

  // A conflict must revoke the card before the first await, even during a sync.
  function duplicate() {
    const previous = cards.get(id)
    if (!previous) return false
    if (!valid || previous.tool !== fields.tool || previous.title !== fields.title ||
        previous.command !== fields.command || JSON.stringify(previous.paths) !== JSON.stringify(fields.paths)) {
      cards.delete(id)
    }
    return true
  }
  pruneCards(now)
  if (duplicate()) return
  const known = rememberId(await sha256Hex('pulse-id|' + id))
  const settings = await settingsPromise
  if (generation !== scope || !settings.showTitles) return
  pruneCards(Date.now())
  if (duplicate()) return
  const retry = retries.get(id)
  if (known && !retry) return
  if (!valid) { retries.delete(id); return }
  const expiresAt = retry ? retry.expiresAt : now + cardTtl
  if (expired(expiresAt, Date.now())) return
  if (!retry && cards.size >= queueLimit) {
    if (retries.size < retryLimit) {
      const fingerprint = sha256Hex(JSON.stringify(fields)).catch(() => null)
      retries.set(id, { expiresAt, fingerprint })
    }
    return
  }
  if (retry) {
    const fingerprint = await retry.fingerprint
    const matches = fingerprint && fingerprint === await sha256Hex(JSON.stringify(fields))
    if (retries.get(id) !== retry) return
    if (!matches || expired(expiresAt, Date.now())) { retries.delete(id); return }
    if (cards.size >= queueLimit) return
    retries.delete(id)
  }
  const card = { ...fields, expiresAt, token: null }
  cards.set(id, card)
  const token = await optional('random.bytes', 24)
  if (cards.get(id) !== card) return
  if (typeof token === 'string' && /^[0-9a-f]{48}$/.test(token)) card.token = token
  else cards.delete(id)
}

async function answer({ id, token, decision }) {
  if (!online || !complete(id, 200) || typeof token !== 'string' || !/^[0-9a-f]{48}$/.test(token)) return
  const connection = peer
  pruneCards(Date.now())
  const card = cards.get(id)
  let ok = false
  if (card && sent.has(card) && card.token === token && (decision === 'allow_once' || decision === 'deny')) {
    cards.delete(id)
    const ack = await optional('requests.answer', { request: id, decision, from: 'Windows Pulse' })
    ok = ack?.request === id && ack.decision === decision
  }
  if (online && connection === peer) {
    await optional('native.send', { type: 'approval_result', id, token, ok })
    schedule()
  }
}

async function onNotice(n) {
  if (n.channel !== 'pulse') return
  if (n.kind === 'permission') {
    try { await queueRequest(n) } catch { /* Missing digest: leave the request in Kettu. */ }
  } else if (['planLimits', 'error', 'turnEnded'].includes(n.kind)) {
    const kind = n.kind === 'planLimits' ? 'limit' : n.kind === 'error' ? 'error' : 'done'
    const fallback = kind === 'limit' ? '模型额度预警' : kind === 'error' ? '执行出错' : '本轮已完成'
    notices.push({ id: kind + '-' + ++sequence, kind, fallback, title: redact(n.title), body: redact(n.text), at: Date.now() })
    if (notices.length > 8) notices.shift()
  } else return
  schedule()
}

// QuickJS has no TextEncoder. Count UTF-8 bytes after JSON escaping, reserving
// the line ending and all approval fields. Never shorten a command to make it fit.
function bytes(value) {
  let size = 0
  for (const ch of JSON.stringify(value)) {
    const code = ch.codePointAt(0)
    size += code < 128 ? 1 : code < 2048 ? 2 : code < 65536 ? 3 : 4
    if (size > 1000000) break
  }
  return size
}
function fit(message) {
  const base = { ...message, sessions: [], bots: [], hosts: [], recentDone: [], notices: [] }
  let left = 1000000 - 1 - bytes(base)
  if (left < 0) return null
  for (const key of ['hosts', 'recentDone', 'notices', 'bots', 'sessions']) {
    for (const item of message[key]) {
      const cost = bytes(item) + 1
      if (cost > left) continue
      base[key].push(item)
      left -= cost
    }
  }
  return base
}

let settingsPromise
let online = false, epoch = 0, peer = 0, sent = new Set()
let timer, expiryTimer, syncing = false, pending = false

function schedule() {
  if (!online || timer !== undefined) return
  timer = setTimeout(() => {
    timer = undefined
    return sync()
  }, 80)
}

async function sync() {
  if (!online) return
  if (syncing) { pending = true; return }
  syncing = true
  const generation = epoch
  try {
    const settings = await settingsPromise
    if (generation !== epoch) return
    const data = await snapshot(settings, generation)
    if (!data || generation !== epoch) return
    const message = fit(data)
    if (!message) return
    await call('native.send', message)
    if (generation !== epoch) return
    sent = new Set(message.approvals)
    // With no other events, expiry still needs to promote the ninth card.
    clearTimeout(expiryTimer)
    if (sent.size) {
      const deadline = Math.min(...message.approvals.map(c => c.expiresAt))
      expiryTimer = setTimeout(sync, Math.max(0, deadline - Date.now()))
    }
  } catch {
    // A write may race native.exited. Do not retry in a loop.
  } finally {
    if (generation === epoch) {
      syncing = false
      if (pending) { pending = false; return sync() }
    }
  }
}

function invalidate() {
  epoch++
  clearTimeout(timer)
  clearTimeout(expiryTimer)
  timer = expiryTimer = undefined
  syncing = pending = false
}
function disconnect() {
  invalidate()
  peer++
  online = false
  previews.clear()
  sent.clear()
}

for (const name of ['created', 'started', 'renamed', 'archived', 'unarchived', 'activityChanged', 'toolFinished', 'needsUser']) {
  kettu.on('session.' + name, schedule)
}
kettu.on('session.turnEnded', event => {
  recordEnd(event)
  schedule()
})
kettu.on('workspace.changed', schedule)
kettu.on('channel.notice', onNotice)
kettu.on('settings.changed', change => {
  invalidate()
  previews.clear()
  if (!change?.key || change.key === 'showTitles') {
    clearRequests()
    sent.clear()
    notices.length = 0
  }
  settingsPromise = readSettings()
  return sync()
})
kettu.on('native.exited', disconnect)
kettu.on('native.message', ({ message }) => {
  if (message?.type === 'ready') {
    disconnect()
    if (message.protocol !== 1) return optional('native.send', { type: 'shutdown' })
    online = true
    return sync()
  }
  if (message?.type === 'approval_decision') return answer(message)
})
settingsPromise = readSettings()

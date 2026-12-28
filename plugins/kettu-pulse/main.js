// Kettu API 1 · kettu-pulse-stdio-v1. Kettu owns process startup and JSON framing.
const call = (...args) => kettu.call(...args)
const origins = ['user', 'bot_main', 'bot_work', 'subagent', 'task', 'routine']
const defaults = {
  style: 'pill', size: 'normal', capsuleMode: 'classic', capsuleMotion: true,
  bandBrightness: '100', flowSpeed: '100', opacity: '100', bottom: false,
  align: 'center', monitor: 'primary', hoverExpand: true, collapseSeconds: '6',
  hideIdle: true, idleHoverWake: true, hideFullscreen: false, onlyAlerts: false, notifyWaiting: true,
  notifyEnd: true, sound: false, showModel: true, showDuration: true,
  showPlan: true, showSessions: true, showSource: true, remoteSessions: false, showTitles: true, preview: false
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
let previousOwner, previousCompletedOwner, lastSelfId = 'local'
const activeTurnOwners = new Map()
let previews = new Map()
let sequence = 0
// Only send public icon keys. Account-qualified ids and custom names stay in Kettu.
const publicAgents = new Set(['codex', 'claude', 'gemini', 'antigravity', 'cursor', 'copilot',
  'opencode', 'deepseek', 'qwen', 'kimi', 'zhipu', 'minimax', 'grok', 'cline', 'devin'])
function publicAgent(value) {
  if (typeof value !== 'string') return null
  const key = value.split('~', 1)[0].trim().toLowerCase()
  if (key === 'claude-code') return 'claude'
  if (key === 'github-copilot' || key === 'githubcopilot') return 'copilot'
  if (key === 'glm') return 'zhipu'
  return publicAgents.has(key) ? key : null
}

function normalizedOrigin(value) {
  return typeof value === 'string' && origins.includes(value) ? value : null
}

function recordEnd({ session, outcome }, restored = false, completedOwner = previousCompletedOwner) {
  const timestamp = session.lastTurn?.endedAt
  const timeUnknown = !Number.isSafeInteger(timestamp) || timestamp <= 0
  // Receipt time can drive expiry, but must not be displayed as the host's end time.
  const endedAt = timeUnknown ? Date.now() : timestamp
  // Archiving a parent can remove the whole chain before the next list call.
  const hostId = session.hostId ?? null
  const effectiveHost = hostId ?? lastSelfId
  const origin = normalizedOrigin(session.origin)
  const turnKey = session.id ? hostKey(effectiveHost, session.id) : null
  let bot
  if (restored) {
    const structural = previousOwner?.(session.id, origin, session.parentId, effectiveHost, false)
    const matched = completedOwner?.(session.id, origin, session.parentId, effectiveHost, endedAt, outcome, timeUnknown)
    if (matched === null || (structural && matched && structural.id !== matched.id)) bot = null
    else bot = structural ?? matched
  } else {
    const structural = previousOwner?.(session.id, origin, session.parentId, effectiveHost, false)
    let liveBot
    if (turnKey && activeTurnOwners.has(turnKey)) {
      const observed = activeTurnOwners.get(turnKey)
      activeTurnOwners.delete(turnKey)
      if (observed?.bot && (observed.turnStartedAt == null || session.turnStartedAt == null || observed.turnStartedAt === session.turnStartedAt)) {
        liveBot = observed.bot
      }
    } else if (origin === 'bot_work' || origin === 'subagent') {
      liveBot = previousOwner?.(session.id, origin, session.parentId, effectiveHost, true)
    }
    const matched = completedOwner?.(session.id, origin, session.parentId, effectiveHost, endedAt, outcome, timeUnknown)
    if (matched === null || (structural && matched && structural.id !== matched.id)) bot = null
    else if (structural && liveBot && structural.id !== liveBot.id) bot = null
    else if (liveBot && matched && liveBot.id !== matched.id) bot = null
    else bot = structural ?? liveBot ?? matched
  }
  const old = session.id ? recentDone.findIndex(d => d.sessionId === session.id && d.hostId === hostId) : -1
  if (old >= 0) {
    if (recentDone[old].endedAt > endedAt || (restored && recentDone[old].endedAt === endedAt)) return
    recentDone.splice(old, 1)
  }
  recentDone.unshift({
    hostId,
    id: 'turn-' + endedAt + '-' + ++sequence, sessionId: session.id,
    agent: publicAgent(session.agent), origin, parentId: session.parentId ?? null, title: session.title || '',
    outcome, endedAt, timeUnknown, restored, botId: bot?.id ?? null, botName: bot?.name ?? ''
  })
  recentDone.sort((a, b) => b.endedAt - a.endedAt)
  if (recentDone.length > 12) recentDone.pop()
}

const activeWorkStatuses = new Set(['running', 'waiting_user'])
const completedWorkStatuses = new Set(['delivered', 'failed', 'cancelled', 'canceled', 'completed', 'error', 'stopped'])
const completedSkewAfterEndMs = 2000
const completedMaxFinalizationMs = 60000
const completedNoCreatedMaxLagMs = 5000
const workCacheTtlMs = 15000
const workMaxAgeMs = 86400000
const activeAttention = new Set([
  'permission', 'question', 'elicitation', 'file_access', 'app', 'origin',
  'waiting', 'auth_required', 'sign_in', 'plan', 'decision', 'step'
])
const activeStates = new Set(['running', 'starting', 'waiting', 'awaiting_permission', 'auth_required', 'sign_in'])

function isActiveSession(s) {
  return (!!s.doing && s.state !== 'closed') ||
    (typeof s.waiting === 'number' ? s.waiting > 0 : !!s.waiting && s.waiting !== 'none' && s.waiting !== 'false') ||
    (s.state !== 'closed' && activeAttention.has(s.attention)) ||
    activeStates.has(s.state)
}

function isCompletedCandidate(session, now) {
  const turn = session?.lastTurn
  return !!session?.id && ['ready', 'closed', 'failed'].includes(session.state) &&
    session.turnStartedAt == null && !session.doing && !(session.waiting > 0) && session.attention !== 'permission' &&
    Number.isSafeInteger(turn?.endedAt) && turn.endedAt > 0 && turn.endedAt <= now &&
    typeof turn.outcome === 'string' && !!turn.outcome
}

function isLocalHost(hostId, selfId) {
  return hostId == null || hostId === '' || hostId === 'local' || hostId === selfId
}

function hostKey(hostId, sessionId) {
  const h = typeof hostId === 'string' && hostId ? hostId : 'local'
  return h.length + ':' + h + sessionId
}

function workOutcomeMatches(status, outcome) {
  const o = typeof outcome === 'string' ? outcome.trim().toLowerCase() : ''
  if (!o) return false
  if (status === 'delivered' || status === 'completed') {
    return !['cancelled', 'canceled', 'failed', 'error', 'stopped', 'interrupted'].includes(o)
  }
  if (status === 'failed' || status === 'error') {
    return o === 'failed' || o === 'error'
  }
  if (status === 'cancelled' || status === 'canceled' || status === 'stopped') {
    return o === 'cancelled' || o === 'canceled' || o === 'stopped' || o === 'interrupted'
  }
  return false
}

function workMatchesTurn(req, endedAt, outcome) {
  if (!Number.isSafeInteger(endedAt) || endedAt <= 0) return false
  if (!Number.isSafeInteger(req.endedAt) || req.endedAt <= 0) return false
  if (!workOutcomeMatches(req.status, outcome)) return false
  const hasCreated = req.createdAt != null
  if (hasCreated && endedAt < req.createdAt) return false
  if (req.startedAt != null && endedAt < req.startedAt) return false
  const diff = req.endedAt - endedAt
  const maxLag = hasCreated ? completedMaxFinalizationMs : completedNoCreatedMaxLagMs
  if (req.status === 'delivered' || req.status === 'completed') {
    return diff >= 0 && diff <= maxLag
  }
  return diff >= -completedSkewAfterEndMs && diff <= maxLag
}

// Extract only non-conflicting local (sessionId -> Bot) active mappings and
// turn-verifiable completed request metadata from read_bot_work.
// Strictly ignores remote targets, archived/superseded/queued requests,
// and never retains or forwards prompt, summary, title, projectPath or text.
function resolveWorkData(bots, workReplies, selfId, visibleLocalIds, knownLocalIds, now) {
  const byId = new Map(bots.map(b => [b.id, b]))
  const activeOwners = new Map()
  const completedBySession = new Map()
  for (const { botId, requests } of workReplies) {
    const bot = byId.get(botId)
    if (!bot || !Array.isArray(requests)) return { activeOwners: new Map(), completedBySession: new Map() }
    for (const req of requests) {
      if (!req || typeof req !== 'object' || req.botId !== botId) continue
      if (typeof req.sessionId !== 'string' || !req.sessionId || req.sessionId.trim() !== req.sessionId || req.sessionId.length > 200) continue
      if (!isLocalHost(req.targetHostId, selfId)) continue
      if (req.supersededBy || req.archivedAt != null) continue
      const status = typeof req.status === 'string' ? req.status.trim().toLowerCase() : ''
      if (req.endedAt == null && activeWorkStatuses.has(status)) {
        if (!visibleLocalIds.has(req.sessionId)) continue
        if (typeof req.updatedAt === 'number' && req.updatedAt > 0 && now - req.updatedAt > workMaxAgeMs) continue
        if (!activeOwners.has(req.sessionId)) activeOwners.set(req.sessionId, bot)
        else if (activeOwners.get(req.sessionId)?.id !== bot.id) activeOwners.set(req.sessionId, null)
      } else if (completedWorkStatuses.has(status) && Number.isSafeInteger(req.endedAt) && req.endedAt > 0) {
        if (!knownLocalIds.has(req.sessionId)) continue
        const entry = {
          bot,
          status,
          createdAt: Number.isSafeInteger(req.createdAt) && req.createdAt > 0 ? req.createdAt : null,
          startedAt: Number.isSafeInteger(req.startedAt) && req.startedAt > 0 ? req.startedAt : null,
          endedAt: req.endedAt
        }
        let list = completedBySession.get(req.sessionId)
        if (!list) {
          list = []
          completedBySession.set(req.sessionId, list)
        }
        list.push(entry)
      }
    }
  }
  return { activeOwners, completedBySession }
}

function makeCompletedOwner(bots, sessions, selfId, activeOwners, completedBySession) {
  const mainOwners = new Map(bots.filter(b => b.sessionId).map(b => [b.sessionId, b]))
  const parents = new Map(sessions.map(s => [hostKey(s.hostId ?? selfId, s.id), s.parentId]))
  function matchDirect(id, endedAt, outcome, isDescendant) {
    const list = completedBySession.get(id)
    if (!list || !list.length) return undefined
    let found
    for (const req of list) {
      let ok
      if (!isDescendant) {
        ok = workMatchesTurn(req, endedAt, outcome)
      } else {
        const start = req.startedAt ?? req.createdAt
        ok = start != null && endedAt >= start && endedAt <= req.endedAt
      }
      if (!ok) continue
      if (!found) found = req.bot
      else if (found.id !== req.bot.id) return null
    }
    return found
  }
  return (id, origin, parentId, hostId, endedAt, outcome, timeUnknown) => {
    if (!id || origin === 'bot_main' || timeUnknown || !Number.isSafeInteger(endedAt) || endedAt <= 0) return undefined
    const effectiveHost = hostId ?? selfId
    if (!isLocalHost(effectiveHost, selfId)) return undefined
    const direct = matchDirect(id, endedAt, outcome, false)
    if (direct === null) return null
    let chained
    if (origin === 'bot_work' || origin === 'subagent') {
      const visited = new Set([id])
      let cur = parentId
      while (cur && !visited.has(cur)) {
        if (mainOwners.has(cur)) { chained = mainOwners.get(cur); break }
        if (activeOwners.has(cur)) {
          const act = activeOwners.get(cur)
          if (act === null) return null
          chained = act
          break
        }
        const comp = matchDirect(cur, endedAt, outcome, true)
        if (comp === null) return null
        if (comp) { chained = comp; break }
        visited.add(cur)
        cur = parents.get(hostKey(effectiveHost, cur))
      }
    }
    if (direct && chained && direct.id !== chained.id) return null
    return direct ?? chained
  }
}

let workDirty = true
let workCache = { at: 0, sig: '', data: { activeOwners: new Map(), completedBySession: new Map() } }

function resetWorkCache() {
  workDirty = true
  workCache = { at: 0, sig: '', data: { activeOwners: new Map(), completedBySession: new Map() } }
}

async function readWorkData(bots, source, selfId, baseOwner, generation) {
  const now = Date.now()
  const visibleLocalIds = new Set()
  const knownLocalIds = new Set()
  const unattributedActiveIds = []
  const unattributedCompletedKeys = new Set()
  for (const s of source) {
    if (!s.id || !isLocalHost(s.hostId, selfId)) continue
    visibleLocalIds.add(s.id)
    knownLocalIds.add(s.id)
    if (isActiveSession(s) && !baseOwner(s.id, s.origin, s.parentId, s.hostId ?? selfId, false)) {
      unattributedActiveIds.push(s.id)
    } else if (isCompletedCandidate(s, now) && s.origin !== 'bot_main' &&
        !baseOwner(s.id, s.origin, s.parentId, s.hostId ?? selfId, false)) {
      unattributedCompletedKeys.add(s.id + '@' + s.lastTurn.endedAt)
    }
  }
  for (const item of recentDone) {
    if (!item.sessionId || !isLocalHost(item.hostId, selfId)) continue
    knownLocalIds.add(item.sessionId)
    if (!item.timeUnknown && item.origin !== 'bot_main' && item.botId == null &&
        !baseOwner(item.sessionId, item.origin, item.parentId, item.hostId ?? selfId, false)) {
      unattributedCompletedKeys.add(item.sessionId + '@' + item.endedAt)
    }
  }
  if (!bots.length || (!unattributedActiveIds.length && !unattributedCompletedKeys.size)) {
    resetWorkCache()
    return { activeOwners: new Map(), completedBySession: new Map() }
  }
  unattributedActiveIds.sort()
  const completedSig = [...unattributedCompletedKeys].sort().join(',')
  const sig = bots.map(b => b.id + ':' + (b.working ?? 0) + ':' + (b.needsUser ?? 0)).join('|') +
    '#' + unattributedActiveIds.join(',') + '#' + completedSig
  if (!workDirty && workCache.sig === sig && now >= workCache.at && now - workCache.at < workCacheTtlMs) {
    return workCache.data
  }
  const listed = await optional('tools.list')
  if (generation !== epoch || !listed?.tools?.some(t => t?.name === 'read_bot_work')) {
    resetWorkCache()
    return { activeOwners: new Map(), completedBySession: new Map() }
  }
  const replies = []
  for (let i = 0; i < bots.length && generation === epoch; i += 4) {
    const batch = await Promise.all(bots.slice(i, i + 4).map(async b => {
      const res = await optional('tools.call', 'read_bot_work', { botId: b.id })
      if (!res || res.failed || !Array.isArray(res.data?.requests)) return null
      return { botId: b.id, requests: res.data.requests }
    }))
    if (batch.some(item => item === null)) {
      resetWorkCache()
      return { activeOwners: new Map(), completedBySession: new Map() }
    }
    replies.push(...batch)
  }
  if (generation !== epoch) return { activeOwners: new Map(), completedBySession: new Map() }
  const data = resolveWorkData(bots, replies, selfId, visibleLocalIds, knownLocalIds, Date.now())
  workDirty = false
  workCache = { at: Date.now(), sig, data }
  return data
}

function groupByBot(bots, sessions, selfId = 'local', directOwners = new Map()) {
  const owners = new Map(bots.filter(b => b.sessionId).map(b => [b.sessionId, b]))
  const parents = new Map(sessions.map(s => [hostKey(s.hostId ?? selfId, s.id), s.parentId]))
  return (id, origin, parentId, hostId = null, allowDirect = true) => {
    if (!isLocalHost(hostId, selfId)) return
    if (origin === 'bot_main') return owners.get(id)
    const effectiveHost = hostId ?? selfId
    const local = isLocalHost(effectiveHost, selfId)
    const hasDirect = allowDirect && local && directOwners.has(id)
    const direct = hasDirect ? directOwners.get(id) : undefined
    if (hasDirect && direct === null) return
    let chained
    if (origin === 'bot_work' || origin === 'subagent') {
      const visited = new Set([id])
      let cur = parentId
      while (cur && !visited.has(cur)) {
        if (owners.has(cur)) { chained = owners.get(cur); break }
        if (local && directOwners.has(cur)) {
          const ancestor = directOwners.get(cur)
          if (ancestor === null) return
          chained = ancestor
          break
        }
        visited.add(cur)
        cur = parents.get(hostKey(effectiveHost, cur))
      }
    }
    if (direct && chained && direct.id !== chained.id) return
    return direct ?? chained
  }
}

function hostDirectory(machines) {
  const hosts = (machines || []).map(h => ({
    id: h.id, name: h.name, platform: h.platform, online: h.online === true, isSelf: !!h.isSelf
  }))
  // SessionInfo in 0.1.109 describes sessions on this host and has no host fields.
  if (!hosts.some(h => h.isSelf)) {
    hosts.unshift({ id: 'local', name: '本机', platform: 'win32', online: true, isSelf: true })
  }
  return hosts
}

function hostSignature(hosts) {
  return JSON.stringify(hosts.map(h => JSON.stringify(h)).sort())
}

async function snapshot(settings, generation, refreshedHosts) {
  const [list, workspace, machines] = await Promise.all([
    optional('sessions.list', { origins, limit: 50 }),
    optional('workspace.bots'),
    refreshedHosts ? null : optional('remote.hosts.list')
  ])
  const source = (list?.sessions || []).slice(0, 50)
  const bots = (workspace?.bots || []).map(b => ({
    id: b.id, name: b.name, handle: b.handle, agent: publicAgent(b.agent), state: b.state,
    working: b.working, needsUser: b.needsUser, sessionId: b.sessionId ?? null
  }))
  const hosts = refreshedHosts ?? hostDirectory(machines)
  const self = hosts.find(h => h.isSelf)
  lastSelfId = self.id
  const baseOwner = groupByBot(bots, source, self.id)
  const { activeOwners, completedBySession } = await readWorkData(bots, source, self.id, baseOwner, generation)
  if (generation !== epoch) return
  const owner = activeOwners.size ? groupByBot(bots, source, self.id, activeOwners) : baseOwner
  const completedOwner = completedBySession.size || activeOwners.size
    ? makeCompletedOwner(bots, source, self.id, activeOwners, completedBySession)
    : undefined
  const visible = text => settings.showTitles && typeof text === 'string' ? text : ''
  const sessions = source.map(s => {
    const { plan, activity } = s
    const host = hosts.find(h => h.id === s.hostId)
    const active = isActiveSession(s)
    const resolved = owner(s.id, s.origin, s.parentId, s.hostId ?? self.id, active)
    if (s.id) {
      const key = hostKey(s.hostId ?? self.id, s.id)
      if (active) {
        if (resolved) activeTurnOwners.set(key, { bot: resolved, turnStartedAt: s.turnStartedAt ?? null })
        else activeTurnOwners.delete(key)
      } else {
        activeTurnOwners.delete(key)
      }
    }
    return {
      id: s.id, title: visible(s.title), origin: s.origin, parentId: s.parentId ?? null,
      botId: resolved?.id ?? null, projectName: s.projectName ?? null,
      agent: publicAgent(s.agent), model: s.model ?? null, state: s.state, doing: s.doing ?? null,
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
        if (!isLocalHost(row.hostId, self.id)) return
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
  previousCompletedOwner = completedOwner
  // A reload can first see only running sessions. Reconcile newer completed turns on
  // subsequent snapshots too, without replaying alerts or deleting missing entries.
  if (source.length) {
    const now = Date.now()
    for (const session of source) {
      if (!isCompletedCandidate(session, now)) continue
      if (recentDone.length === 12 && session.lastTurn.endedAt <= recentDone[11].endedAt) continue
      recordEnd({ session, outcome: session.lastTurn.outcome }, true, completedOwner)
    }
  }
  const botsById = new Map(bots.map(b => [b.id, b]))
  const done = recentDone.map(item => {
    const effHost = item.hostId ?? self.id
    const structural = owner(item.sessionId, item.origin, item.parentId, effHost, false)
    const matched = completedOwner?.(item.sessionId, item.origin, item.parentId, effHost, item.endedAt, item.outcome, item.timeUnknown)
    if (matched === null || (structural && matched && structural.id !== matched.id)) {
      item.botId = null
      item.botName = ''
    } else if (structural) {
      item.botId = structural.id
      item.botName = structural.name
    } else if (item.botId == null && matched) {
      item.botId = matched.id
      item.botName = matched.name
    } else if (item.botId != null && botsById.has(item.botId)) {
      item.botName = botsById.get(item.botId).name
    }
    const { id, sessionId, origin, botId, botName, agent, title, outcome, endedAt } = item
    return {
      id, sessionId, hostId: effHost, origin: normalizedOrigin(origin),
      botId, botName, agent, title: visible(title), outcome, endedAt,
      restored: item.restored, timeUnknown: item.timeUnknown
    }
  })
  const at = Date.now()
  pruneCards(at)
  const approvals = settings.showTitles
    ? [...cards.values()].filter(c => c.token).slice(0, batchSize).map(c => {
      let verified = false
      let sid = null
      if (c.claimedSessionId) {
        const matches = source.filter(s => s.id === c.claimedSessionId && isLocalHost(s.hostId, self.id))
        if (matches.length === 1) {
          verified = true
          sid = c.claimedSessionId
        }
      }
      c.verifiedSession = verified
      c.sessionId = sid
      return {
        id: c.id, title: c.title, tool: c.tool, kind: c.kind, command: c.command,
        paths: c.paths, verifiedSession: c.verifiedSession, sessionId: c.sessionId,
        expiresAt: c.expiresAt, token: c.token
      }
    }) : []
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
// Kettu 0.1.101 clips channel.notice.title to 200 chars with '…' and forwards raw session titles
// that may contain extra spaces, paths, URLs or sensitive text. Sanitize display titles to ''
// when unsafe instead of dropping a compliant single-step execute approval request.
function sanitizeApprovalTitle(s) {
  if (typeof s !== 'string' || /[\p{Cc}\p{Cf}\p{Cs}\u2028\u2029]/u.test(s)) return ''
  const clean = s.trim().replace(/ +/g, ' ')
  if (!clean || clean.length > 200 ||
      /https?:\/\/|[a-z]:[\\/]|\\\\|[\w.+-]+@[\w.-]+\./i.test(clean) || sensitive.test(clean)) return ''
  return clean
}
function normalizeApprovalTool(s) {
  if (s == null || (typeof s === 'string' && /^[ ]*$/.test(s))) return 'Shell'
  if (typeof s !== 'string' || !complete(s, 200)) return null
  return s.trim()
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

function validSessionId(s) {
  return typeof s === 'string' && s.length > 0 && s.length <= 200 && s === s.trim() &&
    s !== '.' && !s.includes('..') && !/[\p{Cc}\p{Cf}\p{Cs}\u2028\u2029/\\]/u.test(s)
}
function authoritativeSessionId(n, r) {
  const reqSid = r.sessionId
  const topSid = n.sessionId
  if (reqSid != null && topSid != null && reqSid !== topSid) return null
  const candidate = reqSid ?? topSid
  return validSessionId(candidate) ? candidate : null
}

// Never associate a request with a session by title, activity, timing, sole-active heuristic or request ID parsing.
async function queueRequest(n) {
  const r = n.request
  if (!r || !complete(r.id, 200)) return
  const now = Date.now(), id = r.id, generation = scope
  const tool = normalizeApprovalTool(r.tool)
  const paths = r.paths == null ? [] : r.paths
  const valid = r.kind === 'execute' && tool !== null &&
    complete(r.command, 2048) && Array.isArray(paths) && paths.length <= 20 &&
    paths.every(p => complete(p, 512))
  const claimedSessionId = valid ? authoritativeSessionId(n, r) : null
  const fields = valid && {
    id, title: sanitizeApprovalTitle(n.title), tool, kind: r.kind, command: r.command,
    paths: paths.slice(), claimedSessionId, verifiedSession: false, sessionId: null
  }

  // A conflict must revoke the card before the first await, even during a sync.
  function duplicate() {
    const previous = cards.get(id)
    if (!previous) return false
    if (!valid || previous.tool !== fields.tool || previous.title !== fields.title ||
        previous.command !== fields.command || previous.claimedSessionId !== fields.claimedSessionId ||
        JSON.stringify(previous.paths) !== JSON.stringify(fields.paths)) {
      cards.delete(id)
      sent.delete(id)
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
  const delivered = sent.get(id)
  let ok = false
  if (card && delivered && delivered.card === card && card.token === token && delivered.token === token &&
      (decision === 'allow_once' || decision === 'deny')) {
    cards.delete(id)
    sent.delete(id)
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
    const kind = n.kind === 'planLimits' ? 'limit' : n.kind === 'error' ? 'error' : 'ended'
    const fallback = kind === 'limit' ? '模型额度预警' : kind === 'error' ? '执行出错' : '本轮已结束'
    notices.push({ id: kind + '-' + ++sequence, kind, fallback, title: redact(n.title), body: redact(n.text), at: Date.now() })
    if (notices.length > 8) notices.shift()
  } else return
  schedule()
}

// QuickJS has no TextEncoder. Count UTF-8 bytes after JSON escaping, reserving
// the line ending and all approval fields. Never shorten a command to make it fit.
const maxSyncBytes = 900000
function bytes(value, limit = maxSyncBytes) {
  const json = JSON.stringify(value)
  if (typeof Buffer !== 'undefined' && Buffer.byteLength) return Buffer.byteLength(json, 'utf8')
  let size = 0
  for (const ch of json) {
    const code = ch.codePointAt(0)
    size += code < 128 ? 1 : code < 2048 ? 2 : code < 65536 ? 3 : 4
    if (size > limit) break
  }
  return size
}
function fit(message) {
  if (bytes(message) <= maxSyncBytes) return message
  for (const row of message.sessions) row.preview = ''
  if (bytes(message) <= maxSyncBytes) return message
  // Remove oldest history first. Keep approval text, identities and state intact.
  if (message.recentDone.length) {
    let size = bytes(message, Infinity)
    while (size > maxSyncBytes && message.recentDone.length) {
      const item = message.recentDone.pop()
      size -= bytes(item, Infinity) + (message.recentDone.length ? 1 : 0)
    }
    if (bytes(message) <= maxSyncBytes) return message
  }
  for (const row of message.sessions) {
    if (row.activity) {
      row.activity.title = row.activity.title?.slice(0, 128) ?? null
      row.activity.detail = row.activity.detail?.slice(0, 256) ?? null
    }
    if (row.plan) row.plan.step = row.plan.step?.slice(0, 128) ?? null
    row.title = row.title?.slice(0, 256) ?? null
    row.projectName = row.projectName?.slice(0, 128) ?? null
  }
  if (bytes(message) <= maxSyncBytes) return message
  // Pathological identity fields cannot be shortened safely. Reserve approvals first.
  const base = { ...message, sessions: [], bots: [], hosts: [], recentDone: [], notices: [] }
  let left = maxSyncBytes - bytes(base)
  if (left < 0) return null
  for (const key of ['hosts', 'sessions', 'bots', 'notices']) {
    for (const item of message[key]) {
      const cost = bytes(item) + 1
      if (cost > left) continue
      base[key].push(item)
      left -= cost
    }
  }
  return bytes(base) <= maxSyncBytes ? base : null
}

let settingsPromise
let online = false, epoch = 0, peer = 0, sent = new Map()
let timer, expiryTimer, syncing = false, pending = false

function schedule() {
  if (!online || timer !== undefined) return
  timer = setTimeout(() => {
    timer = undefined
    return sync()
  }, 80)
}

let hostTimer, lastHosts
function scheduleHostRefresh(generation) {
  if (hostTimer !== undefined) return
  hostTimer = setTimeout(async () => {
    if (generation !== epoch || !online) return
    hostTimer = undefined
    scheduleHostRefresh(generation)
    if (syncing) return
    const baseline = lastHosts
    const machines = await optional('remote.hosts.list')
    if (generation !== epoch || syncing || baseline !== lastHosts || !Array.isArray(machines)) return
    const hosts = hostDirectory(machines)
    if (hostSignature(hosts) !== hostSignature(baseline || [])) return sync(hosts)
  }, 15000)
}

async function sync(refreshedHosts) {
  if (!online) return
  if (syncing) { pending = true; return }
  syncing = true
  const generation = epoch
  try {
    const settings = await settingsPromise
    if (generation !== epoch) return
    if (settings.remoteSessions) scheduleHostRefresh(generation)
    const data = await snapshot(settings, generation, refreshedHosts)
    if (!data || generation !== epoch) return
    const message = fit(data)
    if (!message) return
    await call('native.send', message)
    if (generation !== epoch) return
    lastHosts = data.hosts
    sent = new Map()
    for (const wire of message.approvals) {
      const live = cards.get(wire.id)
      if (live && live.token === wire.token) {
        sent.set(wire.id, {
          card: live, token: wire.token,
          verifiedSession: wire.verifiedSession, sessionId: wire.sessionId
        })
      }
    }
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
  clearTimeout(hostTimer)
  timer = expiryTimer = hostTimer = lastHosts = undefined
  syncing = pending = false
}
function disconnect() {
  invalidate()
  resetWorkCache()
  activeTurnOwners.clear()
  previousCompletedOwner = undefined
  peer++
  online = false
  previews.clear()
  sent.clear()
}

for (const name of ['created', 'started', 'archived', 'unarchived', 'needsUser']) {
  kettu.on('session.' + name, () => {
    workDirty = true
    schedule()
  })
}
for (const name of ['renamed', 'activityChanged', 'toolFinished']) {
  kettu.on('session.' + name, schedule)
}
kettu.on('session.turnEnded', event => {
  recordEnd(event)
  workDirty = true
  schedule()
})
kettu.on('workspace.changed', () => {
  workDirty = true
  schedule()
})
kettu.on('channel.notice', onNotice)
kettu.on('settings.changed', change => {
  invalidate()
  resetWorkCache()
  previews.clear()
  if (!change?.key || change.key === 'showTitles') {
    clearRequests()
    sent.clear()
    notices.length = 0
  }
  settingsPromise = readSettings()
  return sync()
})
kettu.on('action.run', async ({ action }) => {
  if (action !== 'start-pulse') return
  try {
    await kettu.call('native.start')
    return { notice: 'Kettu Pulse 灵动岛正在运行。' }
  } catch {
    return { error: '灵动岛启动失败，请在 Kettu 插件页查看详情。' }
  }
})
kettu.on('native.exited', disconnect)
kettu.on('native.message', async ({ message }) => {
  if (message?.type === 'close') {
    try { await kettu.call('native.stop') } catch { /* Already stopped or host unavailable. */ }
    return
  }
  if (message?.type === 'ready') {
    disconnect()
    if (message.protocol !== 1) return optional('native.send', { type: 'shutdown' })
    online = true
    return sync()
  }
  if (message?.type === 'approval_decision') return answer(message)
})
settingsPromise = readSettings()

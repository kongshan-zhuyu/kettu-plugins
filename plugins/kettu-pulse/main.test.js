const test = require('node:test')
const assert = require('node:assert/strict')
const vm = require('node:vm')
const fs = require('node:fs')
const crypto = require('node:crypto')
const manifest = require('./plugin.json')
const entry = manifest.extensions['sh.kettu']
const source = fs.readFileSync(__dirname + '/main.js', 'utf8')

const copy = value => JSON.parse(JSON.stringify(value))
const bot = { id: 'b', sessionId: 'main', name: '研发管家', handle: 'dev', agent: 'codex',
  state: 'running', working: 2, needsUser: 1 }
const session = (id, origin = 'user', parentId = null) => ({
  id, origin, parentId, agent: 'a', state: 'running', doing: 'execute', attention: 'none',
  waiting: 0, title: '内部标题', projectName: 'Pulse', model: 'model', updatedAt: 80, turnStartedAt: 1,
  plan: { done: 1, total: 2, current: 2, step: '内部步骤' },
  activity: { kind: 'execute', title: '内部活动', detail: '内部参数' }
})
const request = (id, fields = {}, title = '同名') => ({
  channel: 'pulse', kind: 'permission', title,
  request: { id, tool: 'Shell', kind: 'execute', command: 'echo ok', paths: ['C:\\a.ps1'], ...fields }
})

function sandbox(values = {}, sessions = []) {
  let now = 1700000000000, next = 0, registering = true
  const listeners = new Map(), timers = new Map()
  const calls = [], messages = [], answers = []
  const api = {
    'settings.get': key => values[key],
    'sessions.list': () => ({ sessions }),
    'workspace.bots': () => ({ bots: [bot] }),
    'remote.hosts.list': () => [{ id: 'pc', name: 'PC', platform: 'win32', isSelf: true, online: true }],
    'sessions.read': () => ({ turns: [{ assistant: '安全预览' }] }),
    'crypto.sha256': ({ data }) => ({ hex: crypto.createHash('sha256').update(data).digest('hex') }),
    'random.bytes': length => crypto.randomBytes(length).toString('hex'),
    'requests.answer': input => { answers.push(input); return input },
    'tools.list': () => ({ tools: [] }),
    'native.send': message => messages.push(message)
  }
  vm.runInNewContext(source, {
    kettu: {
      on(name, fn) {
        assert.ok(registering && !listeners.has(name))
        listeners.set(name, fn)
      },
      async call(name, ...args) {
        const params = copy(args)
        calls.push([name, ...params])
        return api[name](...params)
      }
    },
    Date: { now: () => now },
    setTimeout(fn, delay) {
      timers.set(++next, { fn, at: now + delay })
      return next
    },
    clearTimeout: id => timers.delete(id)
  }, { filename: 'main.js', codeGeneration: { strings: false, wasm: false } })
  registering = false
  const emit = (name, payload) => listeners.get(name)(payload)
  const receive = message => emit('native.message', { message })
  return {
    api, calls, messages, answers, listeners, timers, emit, receive,
    now: () => now,
    last: () => messages.at(-1),
    ready: () => receive({ type: 'ready', protocol: 1, version: '1.5.2' }),
    notice: n => emit('channel.notice', n),
    choose: ({ id, token }, decision) => receive({ type: 'approval_decision', id, token, decision }),
    change(key, value) {
      values[key] = value
      return emit('settings.changed', { key, value, secret: false })
    },
    async advance(ms = 80) {
      const end = now + ms
      while (true) {
        const due = [...timers].sort((a, b) => a[1].at - b[1].at)[0]
        if (!due || due[1].at > end) break
        timers.delete(due[0])
        now = due[1].at
        await due[1].fn()
      }
      now = end
    }
  }
}

test('native asset matches the published tag and permission', () => {
  const tag = 'kettu-pulse-v' + manifest.version
  const [program] = entry.native.programs
  assert.ok(entry.permissions.includes('native'))
  assert.ok(entry.native.programs.every(p => !Object.hasOwn(p, 'path')))
  assert.equal(manifest.homepage, manifest.repository + '/releases/tag/' + tag)
  assert.equal(program.url, manifest.repository + '/releases/download/' + tag + '/KettuPulse.exe')
  assert.match(program.sha256, /^[0-9a-f]{64}$/)
})

test('Search starts Pulse and confirms it is running on repeated calls', async () => {
  const h = sandbox()
  const [start] = entry.actions
  assert.equal(start.id, 'start-pulse')
  assert.equal(start.title['zh-CN'], '启动 Kettu Pulse 灵动岛')
  h.api['native.start'] = () => {}
  await h.emit('action.run', { action: 'other' })
  for (let i = 0; i < 2; i++) {
    const result = await h.emit('action.run', { action: start.id })
    assert.match(result.notice, /灵动岛正在运行/)
  }
  assert.deepEqual(h.calls.filter(([name]) => name === 'native.start'), [['native.start'], ['native.start']])
})

test('Search returns a friendly error when native start fails', async () => {
  const h = sandbox()
  h.api['native.start'] = () => { throw Error('host refused') }
  const result = await h.emit('action.run', { action: 'start-pulse' })
  assert.match(result.error, /启动失败.*插件页/)
})

test('native close asks the host to stop and tolerates a failed stop', async () => {
  const h = sandbox()
  h.api['native.stop'] = () => true
  await h.receive({ type: 'close' })
  h.api['native.stop'] = () => { throw Error('already stopped') }
  await h.receive({ type: 'close' })
  assert.deepEqual(h.calls.filter(([name]) => name === 'native.stop'), [['native.stop'], ['native.stop']])
})

test('1.5.2 registers synchronously, waits for ready and sends the declared defaults', async () => {
  assert.equal(manifest.version, '1.5.2')
  assert.deepEqual(entry.permissions, ['sessions.summary', 'sessions.content', 'workspace.read', 'bots.manage', 'remote.hosts', 'requests.answer', 'native'])
  assert.deepEqual(entry.native, {
    start: 'auto',
    source: manifest.repository,
    programs: [{
      platform: 'win32',
      arch: 'x64',
      url: 'https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.2/KettuPulse.exe',
      sha256: '6dfd86bfc7630d4d35de05467a3119a84bb579fc43aa68d4c013feb69e266799',
      size: 558592
    }]
  })
  const [program] = entry.native.programs
  assert.equal(Object.hasOwn(program, 'path'), false)
  assert.equal(Object.hasOwn(program, 'run'), false)
  assert.match(program.sha256, /^[0-9a-f]{64}$/)
  assert.ok(Number.isSafeInteger(program.size) && program.size > 0 && program.size <= 209715200)
  assert.ok(program.url.startsWith(entry.native.source + '/releases/download/kettu-pulse-v1.5.2/'))
  assert.equal(/[?#]/.test(program.url), false)
  const h = sandbox()
  assert.deepEqual([...h.listeners.keys()].sort(),
    [...entry.events, 'action.run', 'channel.notice', 'settings.changed', 'native.message', 'native.exited'].sort())
  await h.advance(5000)
  assert.equal(h.messages.length, 0)
  await h.ready()
  assert.equal(h.last().settings.showTitles, true)
  assert.equal(h.last().settings.showSessions, true)
  assert.equal(h.last().settings.preview, false)
  assert.deepEqual(h.last(), {
    type: 'sync', at: h.now(), protocol: 1, sessions: [], recentDone: [], approvals: [], notices: [],
    settings: Object.fromEntries(entry.settings.map(s => [s.key, s.default])),
    bots: [bot], hosts: h.api['remote.hosts.list']()
  })
  await h.receive({ type: 'ping', at: h.now() })
  assert.equal(h.timers.size, 0)
  assert.deepEqual(h.calls.find(([name]) => name === 'sessions.list'), ['sessions.list', {
    origins: ['user', 'bot_main', 'bot_work', 'subagent', 'task', 'routine'], limit: 50
  }])
  assert.ok(h.calls.every(([name]) => Object.hasOwn(h.api, name)))
  await h.receive({ type: 'ready', protocol: 2 })
  assert.deepEqual(h.last(), { type: 'shutdown' })
})

test('parent chains, missing main rows, cycles, local and remote host labels', async () => {
  const rows = [session('main', 'bot_main'), session('work', 'bot_work', 'main'),
    session('child', 'subagent', 'work'), session('x', 'subagent', 'y'), session('y', 'subagent', 'x'),
    { ...session('remote'), hostId: 'other' }]
  const h = sandbox({}, rows)
  h.api['remote.hosts.list'] = () => [{ id: 'other', name: 'Laptop', platform: 'linux', online: true }]
  await h.ready()
  assert.deepEqual(h.last().sessions.map(s => s.botId), ['b', 'b', 'b', null, null, null])
  assert.equal(h.last().sessions[5].hostName, 'Laptop')
  rows.shift()
  h.emit('workspace.changed')
  await h.advance()
  assert.equal(h.last().sessions[1].botId, 'b')
  h.api['workspace.bots'] = h.api['remote.hosts.list'] = () => { throw Error('unavailable') }
  await h.ready()
  assert.deepEqual(h.last().bots, [])
  assert.equal(h.last().hosts[0].isSelf, true)
  assert.equal(h.last().sessions[0].hostId, h.last().hosts[0].id)
})

test('remote Bot origins cannot borrow a local owner and offline remains explicit', async () => {
  const h = sandbox({ showTitles: true, preview: true }, [session('main', 'bot_main'), { ...session('main', 'bot_main'), hostId: 'other' },
    { ...session('work', 'bot_work', 'main'), hostId: 'other' }])
  h.api['remote.hosts.list'] = () => [{ id: 'other', online: false }]
  await h.ready()
  assert.deepEqual(h.last().sessions.map(s => s.botId), ['b', null, null])
  assert.equal(h.calls.filter(([name]) => name === 'sessions.read').length, 1)
  assert.equal(h.last().hosts.find(h => h.id === 'other').online, false)
})

test('remote snapshot access is opt-in and settings changes reach the companion', async () => {
  const h = sandbox()
  await h.ready()
  assert.equal(h.last().settings.remoteSessions, false)
  await h.change('remoteSessions', true)
  assert.equal(h.last().settings.remoteSessions, true)
  await h.change('remoteSessions', false)
  assert.equal(h.last().settings.remoteSessions, false)
})

test('remote heartbeat only syncs directory changes and stops on opt-out or exit', async () => {
  const h = sandbox({ remoteSessions: true })
  const self = h.api['remote.hosts.list']()[0]
  const mac = { id: 'mac', name: 'kongshandeMacBook-Pro.local', online: true }
  await h.ready()
  h.calls.length = 0
  await h.advance(15000)
  assert.deepEqual(h.calls, [['remote.hosts.list']])
  h.api['remote.hosts.list'] = () => [self, mac]
  await h.advance(15000)
  assert.equal(h.messages.length, 2)
  assert.equal(h.last().hosts[1].name, mac.name)
  assert.equal(h.calls.filter(([key]) => key === 'remote.hosts.list').length, 2)
  h.api['remote.hosts.list'] = () => [mac, self]
  await h.advance(15000)
  assert.equal(h.messages.length, 2)
  mac.online = false
  await h.advance(15000)
  assert.equal(h.messages.length, 3)
  assert.equal(h.last().hosts[0].online, false)
  h.api['remote.hosts.list'] = () => { throw Error('busy') }
  await h.advance(15000)
  assert.equal(h.messages.length, 3)
  await h.change('remoteSessions', false)
  assert.equal(h.timers.size, 0)
  await h.change('remoteSessions', true)
  assert.equal(h.timers.size, 1)
  h.emit('native.exited')
  assert.equal(h.timers.size, 0)
})

test('idle edge wake defaults on and syncs independently of capsule hover', async () => {
  const h = sandbox({ hoverExpand: false })
  await h.ready()
  assert.equal(h.last().settings.idleHoverWake, true)
  await h.change('idleHoverWake', false)
  assert.equal(h.last().settings.idleHoverWake, false)
  await h.change('idleHoverWake', true)
  assert.equal(h.last().settings.idleHoverWake, true)
  assert.equal(h.last().settings.hoverExpand, false)
})

test('activity bursts merge, settings sync immediately, exit cancels sends until ready', async () => {
  const h = sandbox()
  await h.ready()
  for (let i = 0; i < 10; i++) h.emit('session.activityChanged', { session: session('x') })
  await h.advance(79)
  assert.equal(h.messages.length, 1)
  await h.advance(1)
  assert.equal(h.messages.length, 2)
  h.emit('session.started')
  await h.change('size', 'large')
  assert.equal(h.last().settings.size, 'large')
  h.emit('session.renamed')
  h.emit('native.exited')
  h.emit('session.archived')
  await h.change('bottom', true)
  await h.advance(30000)
  assert.equal(h.messages.length, 3)
  await h.ready()
  assert.equal(h.last().settings.bottom, true)
})

test('titles off suppresses free text, approval details and preview reads', async () => {
  const row = { ...session('s'), project: '内部路径', background: { detail: '内部任务' } }
  const h = sandbox({ showTitles: false, preview: true }, [row])
  h.emit('session.turnEnded', { session: row, outcome: 'end_turn' })
  for (const kind of ['planLimits', 'turnEnded', 'error']) {
    await h.notice({ channel: 'pulse', kind, title: '内部标题', text: '内部正文' })
  }
  await h.notice(request('r'))
  await h.ready()
  assert.equal(JSON.stringify(h.last()).includes('内部'), false)
  assert.equal(h.last().sessions[0].plan.done, 1)
  assert.equal(h.last().sessions[0].activity.kind, 'execute')
  assert.deepEqual(h.last().notices.map(n => n.kind), ['limit', 'ended', 'error'])
  assert.deepEqual(h.last().approvals, [])
  assert.ok(!h.calls.some(([name]) => name === 'sessions.read'))
  await h.change('preview', false)
  await h.change('showTitles', true)
  assert.equal(h.last().sessions[0].title, row.title)
  assert.equal(h.last().sessions[0].activity.detail, row.activity.detail)
  assert.equal(h.last().approvals.length, 0)
  assert.ok(!h.calls.some(([name]) => name === 'sessions.read'))
})

test('preview requires both settings, filters before truncation and isolates read errors', async () => {
  const replies = ['第一行\n第二行', 'token=private', 'a@b.com', '文'.repeat(70) + '密码', '文'.repeat(70), null]
  const h = sandbox({ showTitles: true, preview: true }, replies.map((_, i) => session(String(i))))
  h.api['sessions.read'] = ({ id }) => {
    if (!replies[id]) throw Error('archived')
    return { turns: [{ assistant: replies[id] }] }
  }
  await h.ready()
  assert.deepEqual(h.last().sessions.map(s => s.preview), ['第一行 第二行', '', '', '', '文'.repeat(64), ''])
  assert.deepEqual(h.calls.find(([name]) => name === 'sessions.read'), ['sessions.read', { id: '0', limit: 1 }])
})

test('unrelated activity does not reread unchanged finished replies', async () => {
  const idle = { ...session('idle'), state: 'ready', turnStartedAt: null, lastTurn: { endedAt: 10 } }
  const h = sandbox({ showTitles: true, preview: true }, [idle, session('active')])
  await h.ready()
  h.emit('session.activityChanged')
  await h.advance()
  assert.equal(h.last().sessions[0].preview, '安全预览')
  idle.lastTurn.endedAt++
  h.emit('session.activityChanged')
  await h.advance()
  const reads = h.calls.filter(([name]) => name === 'sessions.read')
  assert.deepEqual(reads.map(([, arg]) => arg.id), ['idle', 'active', 'active', 'idle', 'active'])
})

test('in-flight preview cannot leak after settings change or exit', async () => {
  for (const exit of [true, false]) {
    const h = sandbox({ showTitles: true, preview: true }, [session('s')])
    const started = Promise.withResolvers(), finish = Promise.withResolvers()
    h.api['sessions.read'] = () => { started.resolve(); return finish.promise }
    const pending = h.ready()
    await started.promise
    if (exit) h.emit('native.exited')
    else await h.change('showTitles', false)
    finish.resolve({ turns: [{ assistant: '内部正文' }] })
    await pending
    assert.equal(h.messages.length, exit ? 0 : 1)
    assert.ok(!JSON.stringify(h.messages).includes('内部'))
  }
})

test('reload seeds real completed turns privately without treating absence or archival as deletion', async () => {
  const done = { ...session('saved'), state: 'ready', doing: null, turnStartedAt: null,
    agent: 'codex~private', lastTurn: { endedAt: 1699999999900, outcome: 'end_turn' } }
  const rows = [done, { ...done, id: 'waiting', waiting: 1 }, { ...done, id: 'new', lastTurn: null },
    { ...done, id: 'active', state: 'running' }, { ...done, id: 'bad', lastTurn: { outcome: 'failed' } }]
  const h = sandbox({ showTitles: false }, rows)
  await h.ready()
  const history = h.last().recentDone
  assert.equal(history.length, 1)
  assert.equal(history[0].sessionId, 'saved')
  assert.equal(history[0].restored, true)
  assert.equal(history[0].agent, 'codex')
  assert.equal(history[0].title, '')
  rows.length = 0
  h.emit('session.archived', { session: done })
  await h.advance()
  assert.deepEqual(h.last().recentDone, history)
  h.emit('session.turnEnded', { session: { ...done, lastTurn: { endedAt: h.now() } }, outcome: 'failed' })
  await h.advance()
  assert.deepEqual(h.last().recentDone.map(d => [d.sessionId, d.restored, d.outcome]), [['saved', false, 'failed']])
})

test('running-only startup recovers later lastTurn without events and retains it on lookup failure', async () => {
  const row = session('later')
  const h = sandbox({}, [row])
  await h.ready()
  assert.deepEqual(h.last().recentDone, [])
  Object.assign(row, { state: 'ready', doing: null, turnStartedAt: null,
    lastTurn: { endedAt: h.now(), outcome: 'end_turn' } })
  h.emit('session.activityChanged')
  await h.advance()
  const first = h.last().recentDone
  assert.deepEqual(first.map(d => [d.sessionId, d.restored]), [['later', true]])
  h.emit('workspace.changed')
  await h.advance()
  assert.deepEqual(h.last().recentDone, first)
  row.lastTurn = { endedAt: h.now(), outcome: 'failed' }
  h.emit('session.activityChanged')
  await h.advance()
  const latest = h.last().recentDone
  assert.deepEqual(latest.map(d => [d.sessionId, d.outcome]), [['later', 'failed']])
  h.api['sessions.list'] = () => { throw new Error('offline') }
  h.emit('workspace.changed')
  await h.advance()
  assert.deepEqual(h.last().recentDone, latest)
})

test('recentDone retains only public live icon keys even after archival with titles hidden', async () => {
  const agents = [' Codex~account@example.com', 'claude-code~private', 'github-copilot~private',
    'GLM', 'antigravity', 'gemini', 'codex-private', 'kettu', 'constructor', null, undefined]
  const expected = ['codex', 'claude', 'copilot', 'zhipu', 'antigravity', 'gemini', null, null, null, null, null]
  const rows = agents.map((agent, i) => ({ ...session(String(i)), agent }))
  const h = sandbox({ showTitles: false }, rows)
  h.api['workspace.bots'] = () => ({ bots: [{ ...bot, agent: 'codex~private' }] })
  await h.ready()
  assert.deepEqual(h.last().sessions.map(s => s.agent), expected)
  assert.equal(h.last().bots[0].agent, 'codex')
  assert.doesNotMatch(JSON.stringify(h.last()), /private|account@/)
  for (const row of rows) h.emit('session.turnEnded', { session: row, outcome: 'end_turn' })
  rows.length = 0
  await h.advance()
  assert.deepEqual(h.last().recentDone.map(d => d.agent), expected.reverse())
  assert.ok(h.last().recentDone.every(d => d.title === ''))
  assert.doesNotMatch(JSON.stringify(h.last()), /private|account@/)
})

test('history keeps latest per device and session without merging identical titles', async () => {
  const h = sandbox()
  await h.ready()
  for (const [hostId, id, endedAt] of [['a', 's', 10], ['b', 's', 20], ['a', 's', 30],
    ['a', 's', 11], ['', 'invalid-host', 15], [null, 'other', 25], [null, null, 40], [null, null, 50]]) {
    h.emit('session.turnEnded', { session: { ...session(id), hostId, lastTurn: { endedAt } }, outcome: 'end_turn' })
  }
  await h.advance()
  assert.ok(h.last().recentDone.every(d => !d.timeUnknown))
  assert.deepEqual(h.last().recentDone.map(d => [d.hostId, d.endedAt]),
    [['pc', 50], ['pc', 40], ['a', 30], ['pc', 25], ['b', 20], ['', 15]])
})

test('recentDone keeps the newest twelve turns with Bot attribution after archival', async () => {
  const rows = [session('work', 'bot_work', 'main')]
  const h = sandbox({ showTitles: true }, rows)
  await h.ready()
  for (let i = 0; i < 14; i++) {
    h.emit('session.turnEnded', { session: session(String(i), 'subagent', 'work'), outcome: i === 13 ? 'error' : 'end_turn' })
  }
  rows.pop()
  await h.advance()
  const done = h.last().recentDone
  assert.equal(done.length, 12)
  assert.ok(done.every(d => d.timeUnknown))
  assert.equal(done.at(-1).sessionId, '2')
  assert.equal(done[0].outcome, 'error')
  assert.equal(done[0].botName, bot.name)
  assert.equal(new Set(done.map(d => d.id)).size, 12)
  await h.change('showTitles', false)
  assert.ok(h.last().recentDone.every(d => d.botId === 'b' && d.title === ''))
})

test('execute approvals bind id and token, allow_once and deny by valid request id without faking session attribution', async () => {
  const h = sandbox({ showTitles: true }, [session('s')])
  await h.notice(request('a', { paths: [] }, '执行 Get-Command Get-FileHash'))
  await h.notice(request('b'))
  await h.ready()
  const [a, b] = h.last().approvals
  assert.equal(a.sessionId, null)
  assert.equal(a.verifiedSession, false)
  assert.deepEqual(a.paths, [])
  assert.equal(b.sessionId, null)
  assert.equal(b.verifiedSession, false)
  assert.match(a.token, /^[0-9a-f]{48}$/)
  assert.equal(a.expiresAt, h.now() + 300000)
  assert.notEqual(a.token, b.token)
  await h.choose({ ...a, token: b.token }, 'deny')
  await h.choose(a, 'allow_always')
  assert.equal(h.answers.length, 0)
  // Valid host-forwarded execute request accepts both allow_once and deny by request ID + token,
  // even when channel.notice does not carry a verified sessionId.
  for (const [card, decision] of [[a, 'allow_once'], [b, 'deny']]) {
    await h.choose(card, decision)
    assert.deepEqual(h.last(), { type: 'approval_result', id: card.id, token: card.token, ok: true })
    await h.choose(card, decision)
    assert.equal(h.last().ok, false)
    await h.notice(request(card.id))
  }
  await h.advance()
  assert.deepEqual(h.last().approvals, [])
  assert.deepEqual(h.answers, [
    { request: 'a', decision: 'allow_once', from: 'Windows Pulse' },
    { request: 'b', decision: 'deny', from: 'Windows Pulse' }
  ])
})

test('session attribution stays separate from request validity and rejects heuristic guessing', async () => {
  const rows = [
    { ...session('solo-wait'), title: '同名标题', waiting: 1, attention: 'permission' },
    { ...session('remote-only'), hostId: 'other' },
    { ...session('solo-wait'), hostId: 'other' }
  ]
  const h = sandbox({ showTitles: true }, rows)
  h.api['remote.hosts.list'] = () => [
    { id: 'pc', name: 'PC', platform: 'win32', isSelf: true, online: true },
    { id: 'other', name: 'Laptop', platform: 'linux', isSelf: false, online: true }
  ]
  // 1) Same title + sole waiting session + request ID containing sessionId: never claims verifiedSession.
  await h.notice(request('req-solo-wait', {}, '同名标题'))
  // 2) Remote sessionId or conflicting top/request sessionId: never claims verifiedSession.
  await h.notice(request('req-remote', { sessionId: 'remote-only' }))
  await h.notice({ ...request('req-conflict', { sessionId: 'solo-wait' }), sessionId: 'other-id' })
  // 3) Authoritative local sessionId verifies only while that local session uniquely exists.
  await h.notice(request('req-vanish', { sessionId: 'solo-wait' }))
  await h.ready()
  const byId = new Map(h.last().approvals.map(c => [c.id, c]))
  assert.equal(byId.get('req-solo-wait').verifiedSession, false)
  assert.equal(byId.get('req-solo-wait').sessionId, null)
  assert.equal(byId.get('req-remote').verifiedSession, false)
  assert.equal(byId.get('req-conflict').verifiedSession, false)
  assert.equal(byId.get('req-vanish').verifiedSession, true)
  assert.equal(byId.get('req-vanish').sessionId, 'solo-wait')

  // Removing solo-wait clears session attribution without invalidating the live request ID itself.
  rows.shift()
  h.emit('session.archived')
  await h.advance()
  const afterVanish = h.last().approvals.find(c => c.id === 'req-vanish')
  assert.equal(afterVanish.verifiedSession, false)
  assert.equal(afterVanish.sessionId, null)
  await h.choose(afterVanish, 'allow_once')
  assert.equal(h.last().ok, true)
  assert.deepEqual(h.answers, [{ request: 'req-vanish', decision: 'allow_once', from: 'Windows Pulse' }])
})

test('a pending answer cannot be replayed or acknowledged to a restarted process', async () => {
  const h = sandbox({ showTitles: true })
  await h.notice(request('r'))
  await h.ready()
  const card = h.last().approvals[0]
  const ack = Promise.withResolvers()
  h.api['requests.answer'] = () => ack.promise
  const pending = h.choose(card, 'deny')
  h.emit('native.exited')
  await h.choose(card, 'allow_once')
  await h.ready()
  ack.resolve({ request: 'r', decision: 'deny' })
  await pending
  assert.deepEqual(h.messages.map(m => m.type), ['sync', 'sync'])
  assert.deepEqual(h.last().approvals, [])
  assert.equal(h.calls.filter(([name]) => name === 'requests.answer').length, 1)
})

test('mismatched host acknowledgements consume the card without retry', async () => {
  const h = sandbox({ showTitles: true })
  await h.notice(request('r'))
  await h.ready()
  const card = h.last().approvals[0]
  const ack = Promise.withResolvers()
  h.api['requests.answer'] = () => ack.promise
  const pending = h.choose(card, 'deny')
  await h.choose(card, 'deny')
  assert.equal(h.last().ok, false)
  ack.resolve({ request: 'other', decision: 'deny' })
  await pending
  assert.equal(h.last().ok, false)
  assert.equal(h.calls.filter(([name]) => name === 'requests.answer').length, 1)
})

test('duplicate preserves TTL and token, conflict revokes immediately, closing titles clears cards', async () => {
  const h = sandbox({ showTitles: true })
  await h.ready()
  await h.notice(request('r'))
  await h.advance()
  const card = h.last().approvals[0]
  await h.notice(request('r'))
  await h.change('style', 'notch')
  assert.deepEqual(h.last().approvals, [card])
  const conflict = h.notice(request('r', { command: 'echo changed' }))
  await h.choose(card, 'deny')
  await conflict
  await h.notice(request('r'))
  await h.notice(request('next'))
  await h.advance()
  assert.deepEqual(h.last().approvals.map(c => c.id), ['next'])
  const next = h.last().approvals[0]
  await h.change('showTitles', false)
  await h.choose(next, 'deny')
  await h.change('showTitles', true)
  assert.deepEqual(h.last().approvals, [])
  assert.equal(h.answers.length, 0)
})

test('only complete non-sensitive channel requests can occupy a batch without wrongly dropping compliant single-step execute', async () => {
  const h = sandbox({ showTitles: true })
  const bad = [
    { ...request('foreign'), channel: 'other' }, { channel: 'pulse', kind: 'permission' },
    request('kind', { kind: 'edit' }), request('cut', { command: 'echo ...' }),
    request('paths', { paths: ['path…'] }), request('tool', { tool: 'shell\n' }),
    request('many', { paths: Array(21).fill('a') }), request('long', { command: 'x'.repeat(2049) }),
    request('longpath', { paths: ['p'.repeat(513)] }),
    request('secret', { command: 'echo token=private' }), request('missing', { command: null })
  ]
  for (const n of bad) await h.notice(n)
  await h.notice(request('cut'))
  // Compliant single-step execute notices with messy/clipped/private session titles, empty tool title,
  // or up to 20 paths (matching Kettu 0.1.101 requestFacts) must NOT be dropped, while private titles stay blanked.
  await h.notice(request('spaced', { tool: '' }, '  WPF  and build auditor  '))
  await h.notice(request('clipped', { paths: Array(12).fill('src/a.cs') }, '长会话标题被宿主截断…'))
  await h.notice(request('private-title', { paths: ['C:\\' + 'a'.repeat(300) + '.cs'] }, '修复 F:\\secret\\repo password=private'))
  await h.notice(request('invisible-title', {}, 'a\u2060b'))
  await h.notice(request('email-title', {}, 'user@example.com'))
  await h.notice(request('ok'))
  await h.ready()
  const byId = new Map(h.last().approvals.map(c => [c.id, c]))
  assert.deepEqual([...byId.keys()], ['spaced', 'clipped', 'private-title', 'invisible-title', 'email-title', 'ok'])
  assert.equal(byId.get('spaced').title, 'WPF and build auditor')
  assert.equal(byId.get('spaced').tool, 'Shell')
  assert.equal(byId.get('clipped').title, '长会话标题被宿主截断…')
  assert.equal(byId.get('clipped').paths.length, 12)
  assert.equal(byId.get('private-title').title, '')
  assert.equal(byId.get('invisible-title').title, '')
  assert.equal(byId.get('email-title').title, '')
  assert.equal(byId.get('ok').title, '同名')
  assert.equal(JSON.stringify(h.last()).includes('password=private'), false)
  assert.equal(JSON.stringify(h.last()).includes('user@example.com'), false)
})

test('expiry promotes queued cards without polling and expired IDs cannot be reused', async () => {
  const h = sandbox({ showTitles: true })
  for (let i = 0; i < 8; i++) await h.notice(request(String(i)))
  await h.ready()
  const card = h.last().approvals[0]
  await h.advance(5000)
  await h.notice(request('ninth'))
  await h.notice(request('0'))
  await h.advance()
  assert.equal(h.last().approvals.length, 8)
  await h.advance(card.expiresAt - h.now())
  assert.deepEqual(h.last().approvals.map(c => c.id), ['ninth'])
  await h.choose(card, 'allow_once')
  assert.equal(h.answers.length, 0)
  await h.notice(request('0'))
  await h.advance(5000)
  assert.deepEqual(h.last().approvals, [])
  assert.equal(h.timers.size, 0)
})

test('64 live cards and 256 fingerprints retain original deadlines and reject overflow replays', async () => {
  const h = sandbox({ showTitles: true })
  const deadline = h.now() + 300000
  for (let i = 0; i <= 320; i++) await h.notice(request(String(i)))
  assert.equal(h.calls.filter(([name]) => name === 'random.bytes').length, 64)
  await h.ready()
  for (let i = 0; i < 8; i++) {
    const batch = h.last().approvals
    assert.equal(batch.length, 8)
    for (const c of batch) await h.choose(c, 'deny')
    await h.advance()
  }
  await h.notice(request('64', { command: 'echo different' }))
  for (const id of ['64', '65', '319', '320', '0']) await h.notice(request(id))
  await h.advance()
  assert.deepEqual(h.last().approvals.map(c => [c.id, c.expiresAt]), [['65', deadline], ['319', deadline]])
})

test('UTF-8 budget trims preview then oldest history before descriptions in Node and QuickJS', () => {
  for (const globals of [{}, { Buffer }]) {
    const fitFrame = vm.runInNewContext(source + '\nfit', {
      ...globals, kettu: { on() {}, call: async () => null }
    })
    const row = { id: 'a', state: 'waiting', preview: '测'.repeat(310000), activity: { detail: '长'.repeat(500) } }
    const data = { sessions: [row], recentDone: [{ id: 'new' }], approvals: [{ token: 'abc' }] }
    assert.equal(fitFrame(data).recentDone.length, 1)
    assert.equal(row.preview, '')
    data.recentDone.push({ id: 'old', title: '测'.repeat(300000) })
    const result = fitFrame(data)
    assert.deepEqual(result.recentDone, [{ id: 'new' }])
    assert.equal(result.sessions[0].activity.detail.length, 500)
    assert.equal(result.approvals[0].token, 'abc')
    assert.ok(Buffer.byteLength(JSON.stringify(result), 'utf8') <= 900000)
  }
})

test('UTF-8 framing trims oversized descriptions without shortening approvals', async () => {
  const rows = Array.from({ length: 50 }, (_, i) => ({ ...session(String(i)), title: '测'.repeat(8000),
    activity: { kind: 'execute', detail: '🚀'.repeat(6000) } }))
  const h = sandbox({ showTitles: true, preview: true }, rows)
  const command = '文'.repeat(2048)
  await h.notice(request('r', { command }))
  await h.ready()
  assert.ok(Buffer.byteLength(JSON.stringify(h.last()) + '\n') <= 900000)
  assert.equal(h.last().sessions.length, 50)
  assert.ok(h.last().sessions.every(s => s.preview === '' && s.state === 'running' && s.activity.detail.length <= 256))
  assert.equal(h.last().approvals[0].command, command)
})

test('in-place reused project sessions attach via read_bot_work with local-only, cache, conflict, expiry and privacy guards', async () => {
  const botA = { ...bot, id: 'bot-a', sessionId: 'main-a', name: '研发管家', handle: 'dev', working: 1, needsUser: 0 }
  const botB = { ...bot, id: 'bot-b', sessionId: 'main-b', name: '运维助手', handle: 'ops', working: 1, needsUser: 1 }
  const reusedA = { ...session('proj-a', 'user', null), title: 'Pulse 1.5 修复' }
  const childOfReusedA = { ...session('sub-a', 'subagent', 'proj-a'), title: '子代理检查' }
  const reusedB = { ...session('proj-b', 'user', null), waiting: 1, attention: 'permission', title: '部署审批' }
  const independent = { ...session('solo-1', 'user', null), title: '普通独立会话' }
  const queuedUserTurn = { ...session('queued-1', 'user', null), title: '用户正在手动运行' }
  const expiredReqSess = { ...session('stale-1', 'user', null), title: '过期请求不误挂' }
  const idleUserSess = { ...session('idle-1', 'user', null), state: 'ready', doing: null, turnStartedAt: null, title: '空闲会话不误挂' }
  const conflicted = { ...session('clash-1', 'user', null), title: '多Bot冲突会话' }
  const chainClash = { ...session('chain-1', 'bot_work', 'main-a'), title: '父链冲突会话' }
  const remoteSameId = { ...session('proj-a', 'user', null), hostId: 'other', title: '远程同名会话' }
  const remoteTarget = { ...session('remote-work', 'user', null), hostId: 'other', title: '远程会话不跨机挂接' }
  const rows = [
    reusedA, childOfReusedA, reusedB, independent, queuedUserTurn, expiredReqSess,
    idleUserSess, conflicted, chainClash, remoteSameId, remoteTarget
  ]

  // 1) Without read_bot_work in tools.list: fail closed without invoking tools.call.
  const hClosed = sandbox({ showTitles: true }, [reusedA, independent])
  await hClosed.ready()
  assert.equal(hClosed.calls.some(([name]) => name === 'tools.call'), false)
  assert.deepEqual(hClosed.last().sessions.map(s => s.botId), [null, null])

  // 2) With read_bot_work available: only active local running/waiting_user requests attach,
  //    reject remote/queued/expired/idle/terminal/superseded/archived/conflicted requests,
  //    keep strict read_bot_work allowlist, and never leak prompt/summary/title/text.
  const h = sandbox({ showTitles: false }, rows)
  const now = h.now()
  const workByBot = {
    'bot-a': [
      {
        id: 'req-a1', botId: 'bot-a', sessionId: 'proj-a', targetHostId: null,
        status: 'running', inPlace: true, visibility: 'project',
        prompt: '内部提示词', summary: '内部摘要', title: '内部工作标题', projectPath: 'F:\\secret\\repo',
        createdAt: now - 5000, updatedAt: now - 1000, endedAt: null, archivedAt: null
      },
      {
        id: 'req-queued', botId: 'bot-a', sessionId: 'queued-1', targetHostId: null,
        status: 'queued', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-expired', botId: 'bot-a', sessionId: 'stale-1', targetHostId: null,
        status: 'running', inPlace: true, visibility: 'project',
        updatedAt: now - 86400001, endedAt: null, archivedAt: null
      },
      {
        id: 'req-idle', botId: 'bot-a', sessionId: 'idle-1', targetHostId: null,
        status: 'running', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-clash-a', botId: 'bot-a', sessionId: 'clash-1', targetHostId: null,
        status: 'running', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-done', botId: 'bot-a', sessionId: 'solo-1', targetHostId: null,
        status: 'delivered', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: now - 200, archivedAt: null
      },
      {
        id: 'req-superseded', botId: 'bot-a', sessionId: 'solo-1', targetHostId: null,
        status: 'running', supersededBy: 'req-newer',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-archived', botId: 'bot-a', sessionId: 'solo-1', targetHostId: null,
        status: 'running', updatedAt: now - 500, endedAt: null, archivedAt: now - 100
      },
      {
        id: 'req-wrong-bot', botId: 'bot-b', sessionId: 'solo-1', targetHostId: null,
        status: 'running', updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-remote-collision', botId: 'bot-a', sessionId: 'solo-1', targetHostId: 'other',
        status: 'running', updatedAt: now - 500, endedAt: null, archivedAt: null
      }
    ],
    'bot-b': [
      {
        id: 'req-b1', botId: 'bot-b', sessionId: 'proj-b', targetHostId: 'pc',
        status: 'waiting_user', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-clash-b', botId: 'bot-b', sessionId: 'clash-1', targetHostId: null,
        status: 'waiting_user', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-chain-clash', botId: 'bot-b', sessionId: 'chain-1', targetHostId: null,
        status: 'running', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      },
      {
        id: 'req-remote-b', botId: 'bot-b', sessionId: 'remote-work', targetHostId: 'other',
        status: 'running', inPlace: true, visibility: 'project',
        updatedAt: now - 500, endedAt: null, archivedAt: null
      }
    ]
  }
  h.api['workspace.bots'] = () => ({ bots: [botA, botB] })
  h.api['remote.hosts.list'] = () => [
    { id: 'pc', name: 'PC', platform: 'win32', isSelf: true, online: true },
    { id: 'other', name: 'Laptop', platform: 'linux', isSelf: false, online: true }
  ]
  h.api['tools.list'] = () => ({ tools: [{ name: 'read_bot_work', permission: 'bots.manage' }] })
  h.api['tools.call'] = (name, input) => {
    assert.equal(name, 'read_bot_work')
    assert.deepEqual(Object.keys(input), ['botId'])
    return { text: '内部纯文本摘要', data: { requests: workByBot[input.botId] || [] }, failed: false, parts: [] }
  }
  await h.ready()
  assert.deepEqual(
    h.last().sessions.map(s => [s.hostId, s.id, s.botId]),
    [
      ['pc', 'proj-a', 'bot-a'],
      ['pc', 'sub-a', 'bot-a'],
      ['pc', 'proj-b', 'bot-b'],
      ['pc', 'solo-1', null],
      ['pc', 'queued-1', null],
      ['pc', 'stale-1', null],
      ['pc', 'idle-1', null],
      ['pc', 'clash-1', null],
      ['pc', 'chain-1', null],
      ['other', 'proj-a', null],
      ['other', 'remote-work', null]
    ]
  )
  assert.equal(JSON.stringify(h.last()).includes('内部'), false)

  // 3) Avoid per-frame polling: activityChanged / toolFinished reuse cached ID-only mapping without extra tools.call.
  const callsAfterReady = h.calls.filter(([name]) => name === 'tools.call').length
  assert.equal(callsAfterReady, 2)
  h.emit('session.activityChanged', { session: reusedA })
  await h.advance(100)
  h.emit('session.toolFinished', { session: reusedA })
  await h.advance(100)
  assert.equal(h.calls.filter(([name]) => name === 'tools.call').length, callsAfterReady)
  assert.equal(h.last().sessions.find(s => s.hostId === 'pc' && s.id === 'proj-a').botId, 'bot-a')

  // TTL expiry refreshes once without requiring a lifecycle event.
  await h.advance(15000)
  h.emit('session.activityChanged', { session: reusedA })
  await h.advance(100)
  assert.equal(h.calls.filter(([name]) => name === 'tools.call').length, callsAfterReady + 2)

  // 4) Ending a reused session invalidates cache, preserves Bot attribution in recentDone,
  //    and leaves a subsequent direct user turn independent.
  h.emit('session.turnEnded', { session: { ...reusedA, lastTurn: { endedAt: h.now() } }, outcome: 'end_turn' })
  workByBot['bot-a'][0] = { ...workByBot['bot-a'][0], status: 'delivered', endedAt: h.now() }
  await h.advance()
  assert.equal(h.last().recentDone[0].sessionId, 'proj-a')
  assert.equal(h.last().recentDone[0].botId, 'bot-a')
  assert.equal(h.last().sessions.find(s => s.hostId === 'pc' && s.id === 'proj-a').botId, null)
  assert.equal(h.last().sessions.find(s => s.hostId === 'pc' && s.id === 'sub-a').botId, null)

  // 5) Partial read_bot_work failure across multiple Bots fails closed for work-request attribution.
  workByBot['bot-a'][0] = { ...workByBot['bot-a'][0], status: 'running', endedAt: null, updatedAt: h.now() }
  h.api['tools.call'] = (name, input) => {
    if (input.botId === 'bot-b') return { text: 'error', data: null, failed: true, parts: [] }
    return { text: '', data: { requests: workByBot[input.botId] || [] }, failed: false, parts: [] }
  }
  h.emit('workspace.changed')
  await h.advance()
  assert.equal(h.last().sessions.find(s => s.hostId === 'pc' && s.id === 'proj-a').botId, null)
  assert.equal(h.last().sessions.find(s => s.hostId === 'pc' && s.id === 'chain-1').botId, 'bot-a')
})

test('reload and recordEnd preserve turn-verified Bot attribution for completed inPlace sessions without guessing', async () => {
  const botA = { ...bot, id: 'bot-a', sessionId: 'main-a', name: '研发管家', handle: 'dev', working: 0, needsUser: 0 }
  const botB = { ...bot, id: 'bot-b', sessionId: 'main-b', name: '运维助手', handle: 'ops', working: 0, needsUser: 0 }
  const t0 = 1700000000000
  const finished = (id, title, endedAt, extra = {}) => ({
    ...session(id, 'user', null),
    title,
    state: 'ready',
    doing: null,
    turnStartedAt: null,
    updatedAt: endedAt,
    lastTurn: { endedAt, outcome: 'end_turn' },
    ...extra
  })
  const rows = [
    finished('main-a', 'Pulse 1.5 修复', t0 - 5000, { origin: 'bot_main', agent: 'codex~acct' }),
    finished('proj-a', 'Pulse 1.5 修复', t0 - 12000, { agent: 'antigravity' }),
    finished('sub-a', '子代理复核', t0 - 20000, { origin: 'subagent', parentId: 'proj-a', agent: 'codex' }),
    finished('sub-late', '用户后续子代理', t0 - 2000, { origin: 'subagent', parentId: 'proj-a', agent: 'codex' }),
    finished('solo-same', 'Pulse 1.5 修复', t0 - 11500, { agent: 'gemini' }),
    finished('user-new-turn', '旧任务续跑用户轮次', t0 - 3000, { agent: 'claude' }),
    finished('clash-done', '多Bot冲突历史', t0 - 15000, { agent: 'codex' }),
    finished('cancel-mismatch', '结果不匹配历史', t0 - 18000, { agent: 'codex' }),
    finished('remote-done', 'Pulse 1.5 修复', t0 - 12000, { hostId: 'other', agent: 'codex' })
  ]
  const workByBot = {
    'bot-a': [
      {
        id: 'req-a-done', botId: 'bot-a', sessionId: 'proj-a', targetHostId: null,
        status: 'delivered', inPlace: true, visibility: 'project',
        prompt: '绝密提示词', summary: '绝密摘要', title: '绝密标题', projectPath: 'F:\\secret',
        createdAt: t0 - 60000, endedAt: t0 - 11200, updatedAt: t0 - 11200, archivedAt: null
      },
      {
        id: 'req-old-turn', botId: 'bot-a', sessionId: 'user-new-turn', targetHostId: null,
        status: 'delivered', inPlace: true, visibility: 'project',
        createdAt: t0 - 180000, endedAt: t0 - 120000, updatedAt: t0 - 120000, archivedAt: null
      },
      {
        id: 'req-clash-a', botId: 'bot-a', sessionId: 'clash-done', targetHostId: null,
        status: 'delivered', inPlace: true, createdAt: t0 - 40000, endedAt: t0 - 14500, archivedAt: null
      },
      {
        id: 'req-cancel', botId: 'bot-a', sessionId: 'cancel-mismatch', targetHostId: null,
        status: 'cancelled', inPlace: true, createdAt: t0 - 40000, endedAt: t0 - 17800, archivedAt: null
      },
      {
        id: 'req-remote', botId: 'bot-a', sessionId: 'remote-done', targetHostId: 'other',
        status: 'delivered', inPlace: true, createdAt: t0 - 40000, endedAt: t0 - 11500, archivedAt: null
      }
    ],
    'bot-b': [
      {
        id: 'req-clash-b', botId: 'bot-b', sessionId: 'clash-done', targetHostId: null,
        status: 'delivered', inPlace: true, createdAt: t0 - 40000, endedAt: t0 - 14200, archivedAt: null
      }
    ]
  }
  const h = sandbox({ showTitles: false }, rows)
  h.api['workspace.bots'] = () => ({ bots: [botA, botB] })
  h.api['remote.hosts.list'] = () => [
    { id: 'pc', name: 'PC', platform: 'win32', isSelf: true, online: true },
    { id: 'other', name: 'Laptop', platform: 'linux', isSelf: false, online: true }
  ]
  h.api['tools.list'] = () => ({ tools: [{ name: 'read_bot_work', permission: 'bots.manage' }] })
  h.api['tools.call'] = (name, input) => {
    assert.equal(name, 'read_bot_work')
    assert.deepEqual(Object.keys(input), ['botId'])
    return { text: '绝密纯文本', data: { requests: workByBot[input.botId] || [] }, failed: false, parts: [] }
  }
  await h.ready()
  const byId = new Map(h.last().recentDone.map(d => [d.hostId + ':' + d.sessionId, d]))
  assert.equal(byId.get('pc:main-a').origin, 'bot_main')
  assert.equal(byId.get('pc:main-a').botId, 'bot-a')
  assert.equal(byId.get('pc:proj-a').origin, 'user')
  assert.equal(byId.get('pc:proj-a').botId, 'bot-a')
  assert.equal(byId.get('pc:proj-a').botName, '研发管家')
  assert.equal(byId.get('pc:sub-a').botId, 'bot-a')
  assert.equal(byId.get('pc:sub-late').botId, null)
  assert.equal(byId.get('pc:solo-same').botId, null)
  assert.equal(byId.get('pc:user-new-turn').botId, null)
  assert.equal(byId.get('pc:clash-done').botId, null)
  assert.equal(byId.get('pc:cancel-mismatch').botId, null)
  assert.equal(byId.get('other:remote-done').botId, null)
  assert.equal(JSON.stringify(h.last()).includes('绝密'), false)

  // Live race: workspace.changed finishes request right before session.turnEnded arrives,
  // and a later direct user turn on the same session stays independent.
  const raceSess = { ...session('race-1', 'user', null), title: '竞态验证', turnStartedAt: h.now() - 2000 }
  rows.push(raceSess)
  workByBot['bot-a'].push({
    id: 'req-race', botId: 'bot-a', sessionId: 'race-1', targetHostId: null,
    status: 'running', inPlace: true, createdAt: h.now() - 3000, updatedAt: h.now() - 500, endedAt: null, archivedAt: null
  })
  h.emit('session.started')
  await h.advance(100)
  assert.equal(h.last().sessions.find(s => s.id === 'race-1').botId, 'bot-a')

  const botTurnEnd = h.now()
  Object.assign(raceSess, { state: 'ready', doing: null, turnStartedAt: null, lastTurn: { endedAt: botTurnEnd, outcome: 'end_turn' } })
  workByBot['bot-a'].at(-1).status = 'delivered'
  workByBot['bot-a'].at(-1).endedAt = botTurnEnd + 150
  h.emit('workspace.changed')
  await h.advance(100)
  h.emit('session.turnEnded', { session: { ...raceSess }, outcome: 'end_turn' })
  await h.advance(100)
  let rec = h.last().recentDone.find(d => d.sessionId === 'race-1')
  assert.equal(rec.botId, 'bot-a')
  assert.equal(rec.restored, false)

  // Subsequent direct user turn on the same session must NOT inherit bot-a.
  await h.advance(5000)
  const userTurnEnd = h.now()
  Object.assign(raceSess, { state: 'ready', doing: null, turnStartedAt: null, lastTurn: { endedAt: userTurnEnd, outcome: 'end_turn' } })
  h.emit('session.turnEnded', { session: { ...raceSess }, outcome: 'end_turn' })
  await h.advance(100)
  rec = h.last().recentDone.find(d => d.sessionId === 'race-1')
  assert.equal(rec.botId, null)
  assert.equal(rec.botName, '')

  // Missing host endedAt (timeUnknown) without live active ownership cannot be guessed.
  h.emit('session.turnEnded', { session: { ...session('unknown-time', 'user', null), lastTurn: null }, outcome: 'end_turn' })
  await h.advance(100)
  assert.equal(h.last().recentDone.find(d => d.sessionId === 'unknown-time').botId, null)
})

test('plugin README English defaults align with Chinese and plugin.json (showTitles=true, preview=false)', () => {
  const readme = fs.readFileSync(__dirname + '/README.md', 'utf8')
  const showTitlesSetting = entry.settings.find(s => s.key === 'showTitles')
  const previewSetting = entry.settings.find(s => s.key === 'preview')
  assert.equal(showTitlesSetting?.default, true)
  assert.equal(previewSetting?.default, false)
  const englishIdx = readme.indexOf('## English')
  assert.ok(englishIdx > 0, 'README contains English section')
  const english = readme.slice(englishIdx)
  assert.equal(english.includes('hidden by default'), false)
  assert.match(english, /shown by default.*showTitles:\s*true/i)
  assert.match(english, /Reply previews are off by default.*preview:\s*false/i)
})

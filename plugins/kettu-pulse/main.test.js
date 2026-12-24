const test = require('node:test')
const assert = require('node:assert/strict')
const vm = require('node:vm')
const fs = require('node:fs')
const crypto = require('node:crypto')
const manifest = require('./plugin.json')
const entry = manifest.extensions['sh.kettu']
const source = fs.readFileSync(__dirname + '/main.js', 'utf8')

const copy = value => JSON.parse(JSON.stringify(value))
const bot = { id: 'b', sessionId: 'main', name: '研发管家', handle: 'dev', agent: 'a',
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
    ready: () => receive({ type: 'ready', protocol: 1, version: '1.5.0' }),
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

test('1.5.0 registers synchronously, waits for ready and sends the declared defaults', async () => {
  assert.equal(manifest.version, '1.5.0')
  assert.deepEqual(entry.permissions, ['sessions.summary', 'sessions.content', 'workspace.read', 'remote.hosts', 'requests.answer', 'native'])
  assert.deepEqual(entry.native, { start: 'auto', source: manifest.repository,
    programs: [{ platform: 'win32', arch: 'x64', path: './bin/KettuPulse.exe' }] })
  const h = sandbox()
  assert.deepEqual([...h.listeners.keys()].sort(),
    [...entry.events, 'channel.notice', 'settings.changed', 'native.message', 'native.exited'].sort())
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
  assert.deepEqual(h.last().notices.map(n => n.kind), ['limit', 'done', 'error'])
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
  assert.equal(done.at(-1).sessionId, '2')
  assert.equal(done[0].outcome, 'error')
  assert.equal(done[0].botName, bot.name)
  assert.equal(new Set(done.map(d => d.id)).size, 12)
  await h.change('showTitles', false)
  assert.ok(h.last().recentDone.every(d => d.botId === 'b' && d.title === ''))
})

test('execute approvals bind id and token, consume once before awaiting host, acknowledge both decisions', async () => {
  const h = sandbox({ showTitles: true }, [session('s')])
  await h.notice(request('a'))
  await h.notice(request('b'))
  await h.ready()
  const [a, b] = h.last().approvals
  assert.equal(a.sessionId, null)
  assert.equal(a.verifiedSession, false)
  assert.match(a.token, /^[0-9a-f]{48}$/)
  assert.equal(a.expiresAt, h.now() + 300000)
  assert.notEqual(a.token, b.token)
  await h.choose({ ...a, token: b.token }, 'deny')
  await h.choose(a, 'allow_always')
  assert.equal(h.answers.length, 0)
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
  await h.choose(card, 'allow_once')
  await conflict
  await h.notice(request('r'))
  await h.notice(request('next'))
  await h.advance()
  assert.deepEqual(h.last().approvals.map(c => c.id), ['next'])
  const next = h.last().approvals[0]
  await h.change('showTitles', false)
  await h.choose(next, 'allow_once')
  await h.change('showTitles', true)
  assert.deepEqual(h.last().approvals, [])
  assert.equal(h.answers.length, 0)
})

test('only complete non-sensitive channel requests can occupy a batch', async () => {
  const h = sandbox({ showTitles: true })
  const bad = [
    { ...request('foreign'), channel: 'other' }, { channel: 'pulse', kind: 'permission' },
    request('kind', { kind: 'edit' }), request('cut', { command: 'echo ...' }),
    request('paths', { paths: ['path…'] }), request('tool', { tool: 'shell\n' }),
    request('many', { paths: Array(9).fill('a') }), request('long', { command: 'x'.repeat(2049) }),
    request('secret', { command: 'echo token=private' }), request('missing', { command: null }),
    ...['任务  标题', 'a\u2060b', 'foo…', 'password=private', 'a@b.com'].map((s, i) => request('bad' + i, {}, s))
  ]
  for (const n of bad) await h.notice(n)
  await h.notice(request('cut'))
  await h.notice(request('ok'))
  await h.ready()
  assert.deepEqual(h.last().approvals.map(c => c.id), ['ok'])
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

test('UTF-8 framing omits oversized rows without shortening approvals', async () => {
  const rows = Array.from({ length: 50 }, (_, i) => ({ ...session(String(i)), title: '测'.repeat(8000) }))
  const h = sandbox({ showTitles: true }, rows)
  const command = '文'.repeat(2048)
  await h.notice(request('r', { command }))
  await h.ready()
  assert.ok(Buffer.byteLength(JSON.stringify(h.last()) + '\n') <= 1000000)
  assert.ok(h.last().sessions.length > 0 && h.last().sessions.length < 50)
  assert.equal(h.last().approvals[0].command, command)
})

// Local test for worker.js: mocked fetch + Map-based KV. Run with: node test.mjs
import worker from './worker.js';

const FAKE_HOOK = 'https://discord.test/api/webhooks/123/SECRET-TOKEN';
let passed = 0, failed = 0;
const check = (name, cond, extra = '') => {
  if (cond) passed++; else { failed++; console.error(`FAIL: ${name} ${extra}`); }
};

// ---- mocks ----
class MapKV {
  constructor() { this.m = new Map(); }
  async get(k) { return this.m.has(k) ? this.m.get(k) : null; }
  async put(k, v) { this.m.set(k, String(v)); }
}
let calls = [];
let discordReply = () => new Response(JSON.stringify({ id: '111', channel_id: '222' }), { status: 200 });
globalThis.fetch = async (url, init) => { calls.push({ url: String(url), init }); return discordReply(); };
const logs = [];
const realLog = console.log;
console.log = (...a) => logs.push(a.join(' '));

const env = (extra = {}) => ({ DISCORD_WEBHOOK_URL: FAKE_HOOK, RATE: new MapKV(), ...extra });
let ipSeq = 0;
const freshIp = () => `10.0.0.${++ipSeq}`;

function body(over = {}) {
  return {
    schema: 1,
    app: { version: '1.8.0', install: 'installer', os: 'Windows 11', cpu: 'Ryzen 7', ram_gb: 16,
      gpu: 'RTX 3070', gpu_type: 'discrete', renderer: 'Forward+', driver: '560.1',
      display: '2560x1440 @ 165 Hz', window_mode: 'fullscreen', fps_cap: '240', graphics: 'high' },
    context: { screen: 'menu', mode: 'gridshot', uptime_s: 123 },
    settings: { sens: '0.35', crosshair: 'green' },
    report: { title: 'Crash on start', what: 'The game crashes when I press play.',
      steps: '1. open\n2. press play', expected: 'It runs', contact: 'someone#1' },
    log_tail: 'line1\nline2',
    ...over,
  };
}
function req(b, { method = 'POST', path = '/report', ip = freshIp(), headers = {} } = {}) {
  const h = { 'content-type': 'application/json', 'x-valtrainer-client': 'ValTrainer/1.8.0',
    'cf-connecting-ip': ip, ...headers };
  for (const k of Object.keys(h)) if (h[k] === null) delete h[k];
  const init = { method, headers: h };
  if (b !== undefined && method !== 'GET' && method !== 'HEAD') init.body = typeof b === 'string' ? b : JSON.stringify(b);
  return new Request(`https://relay.test${path}`, init);
}
const send = async (r, e = env()) => {
  const res = await worker.fetch(r, e);
  const txt = await res.text();
  let j = null; try { j = JSON.parse(txt); } catch {}
  return { status: res.status, txt, j, res };
};
const sentPayload = async (i = calls.length - 1) => {
  const form = calls[i].init.body;
  const file = form.get('files[0]');
  return { p: JSON.parse(form.get('payload_json')), file, fileText: file ? await file.text() : null };
};

// ---- routing / health ----
let r = await send(req(undefined, { method: 'GET', path: '/' }));
check('GET / health', r.status === 200 && r.txt.includes('OK') && !r.txt.includes('SECRET'));
r = await send(req(undefined, { method: 'OPTIONS', path: '/report' }));
check('OPTIONS health', r.status === 200 && r.res.headers.get('content-type').startsWith('text/plain'));
r = await send(req(undefined, { method: 'GET', path: '/nope' }));
check('unknown path 404', r.status === 404 && r.j?.ok === false);
r = await send(req(undefined, { method: 'GET', path: '/report' }));
check('GET /report 405', r.status === 405);
r = await send(req('{}', { method: 'PUT', path: '/' }));
check('PUT / 405', r.status === 405);

// ---- valid report ----
calls = [];
const e1 = env({ BUG_TAG_ID: '1234567890123, 9876543210987,junk' });
r = await send(req(body()), e1);
check('valid -> 200', r.status === 200 && r.j?.ok === true && r.j?.id === '222', r.txt);
check('valid -> exact response keys', r.j && Object.keys(r.j).join() === 'ok,id');
check('discord called once', calls.length === 1);
check('wait=true + same webhook', calls[0].url === FAKE_HOOK + '?wait=true');
check('multipart body', calls[0].init.body instanceof FormData && calls[0].init.method === 'POST');
let { p, file, fileText } = await sentPayload();
check('thread_name', p.thread_name === 'v1.8.0: Crash on start');
check('username', p.username === 'ValTrainer Bug Reports');
check('allowed_mentions', JSON.stringify(p.allowed_mentions) === '{"parse":[]}');
check('applied_tags (comma list, junk dropped)', JSON.stringify(p.applied_tags) === '["1234567890123","9876543210987"]', JSON.stringify(p.applied_tags));
check('content = what', p.content === 'The game crashes when I press play.');
check('one embed, color', p.embeds.length === 1 && p.embeds[0].color === 16729685);
const names = p.embeds[0].fields.map((f) => f.name);
check('embed fields', ['Steps', 'Expected', 'Contact', 'App', 'Context', 'System', 'GPU', 'Display', 'Settings']
  .every((n) => names.includes(n)), names.join());
const fv = (n) => p.embeds[0].fields.find((f) => f.name === n)?.value;
check('App value', fv('App') === 'v1.8.0 · installer');
check('System value', fv('System') === 'Windows 11 · Ryzen 7 · 16 GB RAM');
check('Settings k=v', fv('Settings') === 'sens=0.35\ncrosshair=green');
check('log.txt attached', file && file.name === 'log.txt' && fileText === 'line1\nline2');
check('attachments meta', JSON.stringify(p.attachments) === '[{"id":0,"filename":"log.txt"}]');

// no tag var, no log -> no applied_tags, no file
calls = [];
r = await send(req(body({ log_tail: '' })));
({ p, file } = await sentPayload());
check('no tag / no file', r.status === 200 && !p.applied_tags && !file && !p.attachments);

// ---- validation -> 400 ----
const expect400 = async (name, b, opts) => {
  calls = [];
  const x = await send(req(b, opts));
  check(`400: ${name}`, x.status === 400 && x.j?.ok === false && typeof x.j.error === 'string' && calls.length === 0, x.txt);
};
await expect400('no client header', body(), { headers: { 'x-valtrainer-client': null } });
await expect400('bad client header', body(), { headers: { 'x-valtrainer-client': 'curl/8' } });
await expect400('wrong content-type', body(), { headers: { 'content-type': 'text/plain' } });
await expect400('invalid json', '{nope');
await expect400('schema 2', body({ schema: 2 }));
await expect400('no version', body({ app: { install: 'dev' } }));
await expect400('version too long', body({ app: { version: 'x'.repeat(33) } }));
await expect400('no title', body({ report: { what: 'long enough text here' } }));
await expect400('short title', body({ report: { title: 'ab', what: 'long enough text here' } }));
await expect400('short what', body({ report: { title: 'abc', what: 'short' } }));
await expect400('long steps', body({ report: { title: 'abc', what: 'long enough text', steps: 's'.repeat(1501) } }));
await expect400('long contact', body({ report: { title: 'abc', what: 'long enough text', contact: 'c'.repeat(65) } }));
await expect400('long os', body({ app: { version: '1', os: 'o'.repeat(121) } }));
await expect400('object field', body({ context: { screen: { a: 1 } } }));
await expect400('too many settings', body({ settings: Object.fromEntries([...Array(31)].map((_, i) => [`k${i}`, 'v'])) }));
await expect400('long settings key', body({ settings: { ['k'.repeat(41)]: 'v' } }));
await expect400('long log_tail', body({ log_tail: 'x'.repeat(16001) }));
await expect400('array body', [1, 2]);

// ---- size -> 413 ----
calls = [];
r = await send(req(body({ pad: 'x'.repeat(33 * 1024) })));
check('oversized -> 413', r.status === 413 && r.j?.error === 'too large' && calls.length === 0);
r = await send(req(body({ pad: 'x'.repeat(31 * 1024) })));
check('31 KB with unknown field ok', r.status === 200, r.txt);

// ---- mentions / hygiene ----
calls = [];
r = await send(req(body({ report: { title: '@everyone look', what: 'ping @here and <@123> and <@&456>\u0007\u0000 end\n\n\n\n\n\n\nafter',
  steps: '@everyone' } })));
({ p } = await sentPayload());
const all = JSON.stringify(p);
check('mentions -> 200', r.status === 200);
check('no raw @everyone/@here', !/@everyone|@here|<@\d|<@&\d/.test(all));
check('zwsp inserted', p.content.includes('@​here') && p.thread_name.includes('@​everyone'));
check('control chars stripped', !/[\u0000\u0007]/.test(p.content));
check('blank lines collapsed', p.content.includes('end\n\n\n\nafter') && !p.content.includes('\n\n\n\n\n'));

// ---- Discord limits + settings overflow into log.txt ----
calls = [];
const bigSettings = Object.fromEntries([...Array(30)].map((_, i) => [`setting_${String(i).padStart(2, '0')}_${'k'.repeat(28)}`, 'v'.repeat(120)]));
r = await send(req(body({ settings: bigSettings, log_tail: '',
  report: { title: 'T'.repeat(100), what: 'w'.repeat(1500), steps: 's'.repeat(1500), expected: 'e'.repeat(1500), contact: 'c'.repeat(64) } })));
({ p, fileText } = await sentPayload());
const emb = p.embeds[0];
const total = emb.title.length + emb.fields.reduce((n, f) => n + f.name.length + f.value.length, 0);
check('big -> 200', r.status === 200, r.txt);
check('thread_name <= 100', p.thread_name.length <= 100 && p.thread_name.endsWith('…'));
check('field values <= 1024', emb.fields.every((f) => f.value.length <= 1024 && f.value.length > 0));
check('embed total <= 6000', total <= 6000, String(total));
check('content <= 2000', p.content.length <= 2000);
check('steps truncated with …', fv('Steps').length === 1024 && fv('Steps').endsWith('…'));
check('full settings in log.txt', fileText && fileText.includes('--- settings (full) ---') &&
  Object.keys(bigSettings).every((k) => fileText.includes(`${k}=${'v'.repeat(120)}`)));

// ---- rate limit (KV) ----
const eRate = env();
const ip = '203.0.113.7';
let statuses = [];
for (let i = 0; i < 6; i++) statuses.push((await send(req(body(), { ip }), eRate)));
check('5 allowed', statuses.slice(0, 5).every((x) => x.status === 200));
const sixth = statuses[5];
check('6th -> 429', sixth.status === 429 && sixth.j?.error === 'rate limited' && sixth.j.ok === false);
check('retry_after_s sane', Number.isInteger(sixth.j?.retry_after_s) && sixth.j.retry_after_s > 3500 && sixth.j.retry_after_s <= 3600);
check('Retry-After header', sixth.res.headers.get('retry-after') === String(sixth.j?.retry_after_s));
r = await send(req(body(), { ip: '203.0.113.8' }), eRate);
check('other IP still ok', r.status === 200);
r = await send(req(body(), { ip }), env({ RATE: eRate.RATE, MAX_PER_HOUR: '10' }));
check('MAX_PER_HOUR raises limit', r.status === 200);

// global daily cap
const eDay = env();
await eDay.RATE.put(`day:${new Date().toISOString().slice(0, 10)}`, '200');
r = await send(req(body()), eDay);
check('global cap -> 429', r.status === 429 && r.j.retry_after_s > 0 && r.j.retry_after_s <= 86400);

// in-memory fallback (no KV bound)
const eMem = { DISCORD_WEBHOOK_URL: FAKE_HOOK };
statuses = [];
for (let i = 0; i < 6; i++) statuses.push((await send(req(body(), { ip: '198.51.100.1' }), eMem)).status);
check('memory fallback limits', statuses.join() === '200,200,200,200,200,429', statuses.join());

// ---- failures ----
r = await send(req(body()), { RATE: new MapKV() });
check('missing secret -> 500', r.status === 500 && r.j?.ok === false);
discordReply = () => new Response('{"message":"Unknown Webhook SECRET-TOKEN","code":10015}', { status: 404 });
r = await send(req(body()));
check('discord reject -> 502', r.status === 502 && r.j?.error === 'discord failed');
check('no discord body / secret echoed', !r.txt.includes('Unknown') && !r.txt.includes('SECRET'));
discordReply = () => { throw new TypeError('network down'); };
r = await send(req(body()));
check('discord network error -> 502', r.status === 502);
check('webhook URL never logged', !logs.some((l) => l.includes(FAKE_HOOK)));

// ---- feature suggestions: POST /suggest → #suggestions ----
discordReply = () => new Response('{"id":"333","channel_id":"444"}', { status: 200, headers: { 'content-type': 'application/json' } });
const SUGGEST_HOOK = 'https://discord.test/api/webhooks/456/IDEA-TOKEN';
const idea = (over = {}) => JSON.stringify({ schema: 1, app: { version: '1.12.1', install: 'installer' },
  idea: { title: 'Add a Bind retake @everyone', what: 'A retake drill on Bind A with a teleporter rotate.', why: 'B is too easy', category: 'map', contact: 'zoe', ...over } });
const se = env({ DISCORD_SUGGEST_WEBHOOK_URL: SUGGEST_HOOK, SUGGEST_TAG_ID: '1560441137125269625', SUGGEST_CATEGORY_TAGS: 'drill:1558102473363685496, map:1558102549242970162' });
calls = [];
r = await send(req(idea(), { path: '/suggest' }), se);
check('suggest -> 200 + thread id', r.status === 200 && r.j?.ok === true && r.j?.id === '444', r.txt);
check('suggest -> suggestions webhook', calls.length === 1 && calls[0].url === SUGGEST_HOOK + '?wait=true');
({ p, file } = await sentPayload());
check('suggest thread_name (no version, mention defused)', p.thread_name.startsWith('Add a Bind retake @') && !p.thread_name.includes('@everyone') && !p.thread_name.startsWith('v1'), p.thread_name);
check('suggest username', p.username === 'ValTrainer Suggestions');
check('suggest tags: Open + category', JSON.stringify(p.applied_tags) === '["1560441137125269625","1558102549242970162"]', JSON.stringify(p.applied_tags));
check('suggest fields', p.embeds[0].fields.some((f) => f.name === 'Why') && p.embeds[0].fields.some((f) => f.name === 'Category' && f.value === 'Map'));
check('suggest: no log file', !file && !p.attachments);
// exactly what the game sends (dev dry run of the SUGGEST A FEATURE form)
const GAME_IDEA = '{"schema":1,"app":{"version":"1.12.0","install":"dev"},"idea":{"title":"Crouch-spam strafe drill","what":"A drill where bots crouch-spam while strafing, like low-elo duels, so I can practice not over-flicking.","why":"I keep whiffing on players who crouch mid-fight.","category":"drill","contact":"zoe_aims"}}';
calls = [];
r = await send(req(GAME_IDEA, { path: '/suggest' }), se);
check('game suggestion JSON accepted', r.status === 200 && calls.length === 1, r.txt);
({ p } = await sentPayload());
check('game suggestion tags: Open + New drill', JSON.stringify(p.applied_tags) === '["1560441137125269625","1558102473363685496"]', JSON.stringify(p.applied_tags));
r = await send(req(idea({ category: 'cheats' }), { path: '/suggest' }), se);
check('suggest: unknown category 400', r.status === 400);
r = await send(req(idea({ what: 'short' }), { path: '/suggest' }), se);
check('suggest: too-short idea 400', r.status === 400);
r = await send(req(idea(), { path: '/suggest' }), env());
check('suggest: missing secret -> 500', r.status === 500 && r.j?.error === 'relay not configured');
r = await send(req(idea({ category: '' }), { path: '/suggest' }), env({ DISCORD_SUGGEST_WEBHOOK_URL: SUGGEST_HOOK }));
({ p } = await sentPayload());
check('suggest: no tags configured -> none', r.status === 200 && !p.applied_tags);
// Separate hourly buckets: a reporter who used up bug reports can still suggest.
const kv = new MapKV(); const sameIp = '203.0.113.77';
const ek = env({ RATE: kv, MAX_PER_HOUR: '1', DISCORD_SUGGEST_WEBHOOK_URL: SUGGEST_HOOK });
await send(req(body(), { ip: sameIp }), ek);
const second = await send(req(body(), { ip: sameIp }), ek);
const sug = await send(req(idea(), { path: '/suggest', ip: sameIp }), ek);
check('report and suggest have separate hourly limits', second.status === 429 && sug.status === 200, `${second.status} ${sug.status}`);

// ---- moderator commands: POST /interactions (/close, /reopen) ----
const keys = await crypto.subtle.generateKey({ name: 'Ed25519' }, true, ['sign', 'verify']);
const PUB = Buffer.from(await crypto.subtle.exportKey('raw', keys.publicKey)).toString('hex');
const ie = (extra = {}) => env({ DISCORD_PUBLIC_KEY: PUB, DISCORD_BOT_TOKEN: 'BOT-SECRET', ...extra });
async function ireq(obj, { sign = true, tamper = false } = {}) {
  const raw = JSON.stringify(obj), ts = '1760600000';
  const sig = Buffer.from(await crypto.subtle.sign({ name: 'Ed25519' }, keys.privateKey, new TextEncoder().encode(ts + raw))).toString('hex');
  const h = { 'content-type': 'application/json', 'x-signature-timestamp': ts };
  if (sign) h['x-signature-ed25519'] = sig;
  return new Request('https://relay.test/interactions', { method: 'POST', headers: h, body: tamper ? raw.replace('close', 'clos3') : raw });
}
const pending = [];
const ctx = { waitUntil: (p) => pending.push(p) };
const isend = async (r, e = ie()) => {
  const res = await worker.fetch(r, e, ctx);
  await Promise.all(pending.splice(0));
  const txt = await res.text();
  let j = null; try { j = JSON.parse(txt); } catch {}
  return { status: res.status, txt, j };
};
const MOD = String(1n << 34n), NOBODY = String((1n << 10n) | (1n << 11n));
const cmd = (name, options = [], { perms = MOD, chType = 11 } = {}) => ({
  type: 2, application_id: 'APP', token: 'ITOKEN', channel_id: 'T1', channel: { id: 'T1', type: chType },
  member: { permissions: perms, user: { id: '42' } }, data: { name, options },
});
// Discord API mock: a #bug-reports post tagged Open + Crash, its forum, and the interaction webhook.
const BUG_FORUM = { id: 'F1', type: 15, name: 'bug-reports', available_tags: [
  { id: 'open', name: 'Open' }, { id: 'prog', name: 'In progress' }, { id: 'fixed', name: 'Fixed' },
  { id: 'wont', name: 'Won’t fix' }, { id: 'crash', name: 'Crash' }] };
let threadTags = ['open', 'crash'];
discordReply = () => new Response('{}', { status: 200 });
globalThis.fetch = async (url, init = {}) => {
  url = String(url); calls.push({ url, init });
  const m = init.method || 'GET';
  if (m === 'GET' && url.endsWith('/channels/T1')) return Response.json({ id: 'T1', parent_id: 'F1', applied_tags: threadTags });
  if (m === 'GET' && url.endsWith('/channels/F1')) return Response.json(BUG_FORUM);
  return discordReply(url, init);
};

let ir = await isend(await ireq({ type: 1 }));
check('interactions: PING -> PONG', ir.status === 200 && ir.j?.type === 1, ir.txt);
ir = await isend(await ireq({ type: 1 }, { sign: false }));
check('interactions: unsigned -> 401', ir.status === 401);
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }]), { tamper: true }));
check('interactions: tampered body -> 401', ir.status === 401);
ir = await isend(await ireq({ type: 1 }), ie({ DISCORD_PUBLIC_KEY: '' }));
check('interactions: no public key -> 401', ir.status === 401);

calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }], { perms: NOBODY })));
check('close: non-moderator refused privately', ir.j?.type === 4 && ir.j.data.flags === 64 && /moderators/.test(ir.j.data.content) && calls.length === 0, ir.txt);
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }], { chType: 0 })));
check('close: outside a post refused', ir.j?.type === 4 && /inside a/.test(ir.j.data.content) && calls.length === 0, ir.txt);
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }])), ie({ DISCORD_BOT_TOKEN: '' }));
check('close: no bot token -> private note', ir.j?.type === 4 && /DISCORD_BOT_TOKEN/.test(ir.j.data.content));

calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }, { name: 'reason', value: 'Fixed in 1.13.0 @everyone' }])));
check('close fixed: deferred answer', ir.status === 200 && ir.j?.type === 5, ir.txt);
const edit = calls.find((c) => c.url.endsWith('/webhooks/APP/ITOKEN/messages/@original') && c.init.method === 'PATCH');
const reply = edit && JSON.parse(edit.init.body);
check('close fixed: reply text', reply && reply.content.startsWith('✅ **Fixed** · by <@42>') && reply.content.includes('Fixed in 1.13.0') && !reply.content.includes('@everyone'), reply?.content);
check('close fixed: no pings', reply && Array.isArray(reply.allowed_mentions?.parse) && reply.allowed_mentions.parse.length === 0);
const patch = calls.find((c) => c.url.endsWith('/channels/T1') && c.init.method === 'PATCH');
const pb = patch && JSON.parse(patch.init.body);
check('close fixed: Open -> Fixed, category kept, closed', pb && JSON.stringify(pb.applied_tags) === '["fixed","crash"]' && pb.archived === true, patch?.init.body);
check('close fixed: reply before closing', calls.indexOf(edit) < calls.indexOf(patch));
check('close fixed: bot token only to discord.com', calls.filter((c) => JSON.stringify(c.init.headers || {}).includes('BOT-SECRET')).every((c) => c.url.startsWith('https://discord.com/api/v10/channels/')));

calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'wontfix' }])));
const pw = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
check("close won't fix: curly apostrophe tag matched", JSON.stringify(pw.applied_tags) === '["wont","crash"]', JSON.stringify(pw));

calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'added' }])));
check('close added in #bug-reports: refused, nothing changed', !calls.some((c) => c.url.endsWith('/channels/T1') && c.init.method === 'PATCH')
  && calls.some((c) => c.init.method === 'DELETE') && calls.some((c) => c.url.endsWith('/webhooks/APP/ITOKEN') && JSON.parse(c.init.body).flags === 64));

calls = []; threadTags = ['fixed', 'crash'];
ir = await isend(await ireq(cmd('reopen')));
const pr = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
check('reopen: Fixed -> Open, not archived, unlocked', JSON.stringify(pr.applied_tags) === '["open","crash"]' && pr.archived === false && pr.locked === false, JSON.stringify(pr));

calls = []; threadTags = ['open'];
discordReply = (url, init) => (url.endsWith('/channels/T1') && init.method === 'PATCH' ? new Response('{}', { status: 403 }) : new Response('{}', { status: 200 }));
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }], { perms: String(1n << 3n) })));
check('close: admin allowed; 403 on closing -> private note', calls.some((c) => c.url.endsWith('/webhooks/APP/ITOKEN') && /Manage Posts/.test(JSON.parse(c.init.body).content)));
calls = []; threadTags = ['open', 'crash'];
discordReply = () => new Response('{}', { status: 200 });
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'custom' }])));
check('custom without reason: refused privately', ir.j?.type === 4 && /reason/.test(ir.j.data.content) && calls.length === 0, ir.txt);
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'custom' }, { name: 'reason', value: 'Answered in #help, closing.' }])));
const ce = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/messages/@original'))?.init.body || '{}');
const cp = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
check('custom: reply has the reason', ce.content?.startsWith('\u{1F512} **Closed** \u00B7 by <@42>\nAnswered in #help, closing.'), ce.content);
check('custom: no "Closed" tag in the forum -> tags kept, post closed', JSON.stringify(cp.applied_tags) === '["open","crash"]' && cp.archived === true, JSON.stringify(cp));
BUG_FORUM.available_tags.push({ id: 'dup', name: 'Duplicate' });
calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'duplicate' }, { name: 'note', value: 'See the older post' }])));
const dp = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
const de = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/messages/@original'))?.init.body || '{}');
check('duplicate: Open -> Duplicate tag', JSON.stringify(dp.applied_tags) === '["dup","crash"]', JSON.stringify(dp));
check('old "note" option still read', de.content?.includes('See the older post'), de.content);
calls = []; threadTags = ['open'];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'wontfix' }, { name: 'lock', value: true }])));
const lp = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
const le = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/messages/@original'))?.init.body || '{}');
check('lock: closed and locked', lp.archived === true && lp.locked === true, JSON.stringify(lp));
check('lock: reply says only a moderator can reopen', /only a moderator can reopen/.test(le.content) && !/Reply here/.test(le.content), le.content);
calls = [];
ir = await isend(await ireq(cmd('close', [{ name: 'status', value: 'fixed' }])));
const np = JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/channels/T1'))?.init.body || '{}');
check('no lock: locked left alone', !('locked' in np), JSON.stringify(np));
// ---- /supporter: the supporter server checks the donation, the bot gives the role ----
const sup = (email, extra = {}) => ({ type: 2, application_id: 'APP', token: 'ITOKEN', guild_id: 'G1', channel_id: 'C1',
  member: { permissions: NOBODY, user: { id: '42' } }, data: { name: 'supporter', options: [{ name: 'email', value: email }] }, ...extra });
let supAnswer = { ok: true, name: 'Ido' }, roleStatus = 204;
globalThis.fetch = async (url, init = {}) => {
  url = String(url); calls.push({ url, init });
  const m = init.method || 'GET';
  if (url.includes('supabase.co')) return Response.json(supAnswer);
  if (m === 'GET' && url.endsWith('/guilds/G1/roles')) return Response.json([{ id: 'R0', name: '@everyone' },
    { id: 'RK', name: 'Ko-fi Bot', managed: true }, { id: 'RS', name: '\u{1F375} Supporter' }]);
  if (m === 'PUT' && url.includes('/roles/')) return new Response(null, { status: roleStatus });
  return new Response('{}', { status: 200 });
};
const supEdit = () => JSON.parse(calls.find((c) => c.init.method === 'PATCH' && c.url.endsWith('/messages/@original'))?.init.body || '{}');
calls = [];
ir = await isend(await ireq(sup('me@x.com')));
check('supporter: deferred, only they see it', ir.j?.type === 5 && ir.j.data?.flags === 64, ir.txt);
const fwd = calls.find((c) => c.url.includes('supabase.co'));
check('supporter: Discord-signed body forwarded unchanged (no secret)', fwd && fwd.init.headers['x-signature-ed25519']?.length === 128
  && new TextDecoder().decode(fwd.init.body).includes('me@x.com') && !JSON.stringify(fwd.init.headers).includes('BOT-SECRET'));
const put = calls.find((c) => c.init.method === 'PUT');
check('supporter: the non-managed "Supporter" role given to the caller', put && put.url.endsWith('/guilds/G1/members/42/roles/RS'), put?.url);
check('supporter: thank-you answer', /Supporter\*\* role/.test(supEdit().content || ''), supEdit().content);
calls = []; supAnswer = { ok: false, error: 'not_found' };
ir = await isend(await ireq(sup('nobody@x.com')));
check('supporter: unknown email -> no role, helpful answer', !calls.some((c) => c.init.method === 'PUT') && /couldn't find a donation/.test(supEdit().content || ''));
calls = []; supAnswer = { ok: false, error: 'linked_elsewhere' };
ir = await isend(await ireq(sup('me@x.com')));
check('supporter: payment linked to someone else -> no role', !calls.some((c) => c.init.method === 'PUT') && /another Discord account/.test(supEdit().content || ''));
calls = []; supAnswer = { ok: true, name: 'Ido' }; roleStatus = 403;
ir = await isend(await ireq(sup('me@x.com')));
check('supporter: role refused (403) -> says a moderator will add it', /Manage Roles/.test(supEdit().content || ''), supEdit().content);
calls = []; roleStatus = 204;
ir = await isend(await ireq(sup('me@x.com', { guild_id: undefined, member: undefined, user: { id: '42' } })));
check('supporter: in a DM -> refused, nothing called', ir.j?.type === 4 && calls.length === 0, ir.txt);
ir = await isend(await ireq(sup('me@x.com')), ie({ SUPPORTER_ROLE_ID: 'RX' }));
check('supporter: SUPPORTER_ROLE_ID ignored unless numeric', calls.some((c) => c.init.method === 'PUT' && c.url.endsWith('/roles/RS')));
calls = [];
ir = await isend(await ireq(sup('me@x.com')), ie({ SUPPORTER_ROLE_ID: '777' }));
check('supporter: SUPPORTER_ROLE_ID used when set', calls.some((c) => c.init.method === 'PUT' && c.url.endsWith('/roles/777')) && !calls.some((c) => c.url.endsWith('/roles')));

// ---- beta testers: /beta-tester -> form -> Accept / Decline -> weekly check (beta-activity.mjs) ----
const { run: betaRun, client: betaClient, decide, parseState } = await import('./beta-activity.mjs');
const DAY = 86400, T0 = 1766700000;                                             // 2025-12-25
const idAt = (t, n = 0) => String((BigInt(t * 1000 - 1420070400000) << 22n) + BigInt(n));   // a Discord id made at t
const realNow = Date.now;
let clock = T0;
Date.now = () => clock * 1000;
const B = { role: '9000001', channel: '9000002', apply: '9000003' };
const be = (extra = {}) => ie({ BETA_ROLE_ID: B.role, BETA_CHANNEL_ID: B.channel, BETA_APPLY_CHANNEL_ID: B.apply, ...extra });
const ADMIN = String(1n << 3n);
// A small Discord: channels with messages, members with roles, forum posts, direct messages.
let D;
const reset = () => { D = { msgs: { [B.apply]: [], [B.channel]: [] }, members: { 42: [], 43: [], 44: [] }, dms: [], dmOpen: true,
  active: [], archived: { 9000010: [], 9000011: [], [B.channel]: [] }, roleStatus: 204, seq: 0, readFails: false }; calls = []; };
globalThis.fetch = async (url, init = {}) => {
  url = String(url); calls.push({ url, init });
  const m = init.method || 'GET', b = typeof init.body === 'string' ? JSON.parse(init.body) : null, path = url.replace('https://discord.com/api/v10', '');
  let x;
  if (url.startsWith('https://discord.test/')) return Response.json({ id: '111', channel_id: '222' });
  if (D.readFails && m === 'GET') return new Response('{}', { status: 500 });
  if ((x = /^\/channels\/(\w+)\/messages(\?.*)?$/.exec(path)) && m === 'GET') return Response.json([...(D.msgs[x[1]] || [])].reverse().slice(0, 100));
  if ((x = /^\/channels\/(\w+)\/messages$/.exec(path)) && m === 'POST') {
    if (x[1].startsWith('DM')) { if (!D.dmOpen) return new Response('{}', { status: 403 }); D.dms.push({ to: x[1].slice(2), ...b }); return Response.json({ id: '1' }); }
    const msg = { id: idAt(clock, ++D.seq), author: { id: 'BOT' }, ...b }; D.msgs[x[1]].push(msg); return Response.json(msg);
  }
  if ((x = /^\/channels\/(\w+)\/messages\/(\d+)$/.exec(path)) && m === 'PATCH') { Object.assign(D.msgs[x[1]].find((q) => q.id === x[2]), b); return Response.json({}); }
  if (path === '/users/@me/channels') return Response.json({ id: 'DM' + b.recipient_id });
  if ((x = /^\/guilds\/G1\/members\/(\d+)\/roles\/(\d+)$/.exec(path))) {
    if (D.roleStatus !== 204) return new Response('{}', { status: D.roleStatus });
    D.members[x[1]] = m === 'PUT' ? [...new Set([...D.members[x[1]], x[2]])] : D.members[x[1]].filter((r) => r !== x[2]);
    return new Response(null, { status: 204 });
  }
  if ((x = /^\/guilds\/G1\/members\/(\d+)$/.exec(path))) return D.members[x[1]] ? Response.json({ roles: D.members[x[1]] }) : new Response('{}', { status: 404 });
  if (path === '/guilds/G1/threads/active') return Response.json({ threads: D.active });
  if ((x = /^\/channels\/(\w+)\/threads\/archived/.exec(path))) return Response.json({ threads: D.archived[x[1]], has_more: false });
  if (path.endsWith('/messages/@original') && m === 'PATCH' && D.clicked) { Object.assign(D.clicked, b); return Response.json({}); }
  return new Response('{}', { status: 200 });
};
const who = (id, perms = NOBODY, roles = []) => ({ permissions: perms, roles, user: { id, username: `user${id}`, global_name: `Player ${id}` } });
const base = { application_id: 'APP', token: 'ITOKEN', guild_id: 'G1', channel_id: 'C1' };
const applyForm = (id, over = {}) => ({ type: 5, ...base, member: who(id), data: { custom_id: 'beta:form', components: [{ type: 10, id: 1 },
  ...Object.entries({ plays: 'Gold 2, daily', test: 'The new maps and the coach', pc: 'RTX 3070, 1440p 165 Hz', ...over })
    .map(([k, v]) => ({ type: 18, component: { type: 4, custom_id: k, value: v } }))] } });
const click = (msg, how, member) => { D.clicked = msg; return { type: 3, ...base, message: structuredClone(msg), member,
  data: { component_type: 2, custom_id: msg.components[0].components[how === 'ok' ? 0 : 1].custom_id } }; };
const told = () => JSON.parse(calls.filter((c) => c.url.includes('/webhooks/APP/')).pop()?.init.body || '{}').content || '';
const rec = (n = 0) => D.msgs[B.apply][n];

reset();
ir = await isend(await ireq({ type: 2, ...base, member: who('42'), data: { name: 'beta-tester' } }), be());
check('beta: command opens the form', ir.j?.type === 9 && ir.j.data.custom_id === 'beta:form' && calls.length === 0, ir.txt);
const inputs = ir.j.data.components.filter((c) => c.type === 18);
check('beta: form fits Discord\'s limits', ir.j.data.title.length <= 45 && ir.j.data.components.length <= 5
  && inputs.every((c) => c.label.length <= 45 && c.description.length <= 100 && c.component.max_length <= 1024));
ir = await isend(await ireq({ type: 2, ...base, member: who('42', NOBODY, [B.role]), data: { name: 'beta-tester' } }), be());
check('beta: already a tester -> told so', ir.j?.type === 4 && /already/.test(ir.j.data.content));
ir = await isend(await ireq({ type: 2, ...base, guild_id: undefined, member: undefined, data: { name: 'beta-tester' } }), be());
check('beta: in a DM -> refused', ir.j?.type === 4 && /server/.test(ir.j.data.content));

ir = await isend(await ireq(applyForm('42', { test: 'maps @everyone [x](https://evil.test)' })), be());
check('beta: application posted privately with two buttons', ir.j?.type === 5 && ir.j.data.flags === 64 && D.msgs[B.apply].length === 1
  && rec().components[0].components.map((c) => c.custom_id).join() === 'beta:ok:42,beta:no:42', ir.txt);
check('beta: nobody is pinged, text is defused', rec().allowed_mentions.parse.length === 0 && !JSON.stringify(rec().embeds).includes('@everyone') && !JSON.stringify(rec().embeds).includes('](http'));
check('beta: applicant gets a thank-you', /application is in/.test(told()), told());
await isend(await ireq(applyForm('42')), be());
check('beta: second application while waiting -> refused', D.msgs[B.apply].length === 1 && /already applied/.test(told()), told());

ir = await isend(await ireq(click(rec(), 'ok', who('43'))), be());
check('beta: only admins can answer', ir.j?.type === 4 && /Only admins/.test(ir.j.data.content) && D.members[42].length === 0 && !parseState(rec()).accepted);
D.roleStatus = 403;
await isend(await ireq(click(rec(), 'ok', who('1', ADMIN))), be());
check('beta: role refused by Discord -> says why, stays open', /Manage Roles/.test(told()) && !parseState(rec()).accepted && rec().components.length === 1, told());
D.roleStatus = 204;
ir = await isend(await ireq(click(rec(), 'ok', who('1', ADMIN))), be());
check('beta: Accept gives the role and closes the application', ir.j?.type === 6 && D.members[42].includes(B.role) && rec().components.length === 0
  && /Accepted/.test(rec().content) && parseState(rec()).accepted === T0 && parseState(rec()).id === '42', rec().content);
check('beta: welcome in the testers channel pings only them', D.msgs[B.channel].length === 1 && D.msgs[B.channel][0].allowed_mentions.users.join() === '42');

await isend(await ireq(applyForm('43')), be());
await isend(await ireq(click(rec(1), 'no', who('1', ADMIN))), be());
check('beta: Decline gives no role and tells them', D.members[43].length === 0 && /Declined/.test(rec(1).content) && D.dms.length === 1 && D.dms[0].to === '43');
await isend(await ireq(applyForm('43')), be());
check('beta: declined -> can apply again only after 14 days', D.msgs[B.apply].length === 2 && /apply again/.test(told()), told());
clock = T0 + 15 * DAY;
await isend(await ireq(applyForm('43')), be());
check('beta: ...and then it works', D.msgs[B.apply].length === 3);
await isend(await ireq(applyForm('44')), be()); D.dmOpen = false;
await isend(await ireq(click(rec(3), 'no', who('1', ADMIN))), be());
check('beta: Decline with closed DMs -> the admin is told', /weren't told/.test(told()), told());

// reports from the app with their Discord name
const credited = async (contact, path = '/report') => { const b = path === '/report' ? body({ report: { ...body().report, contact } })
  : { schema: 1, app: { version: '1.29.0' }, idea: { title: 'An idea', what: 'Something new to try out', contact } };
  await send(req(b, { path }), be({ DISCORD_SUGGEST_WEBHOOK_URL: FAKE_HOOK })); return parseState(rec()).report; };
check('beta: a stranger\'s report credits nobody', !(await credited('someone_else')) && !(await credited('')));
check('beta: app report with the username is credited', (await credited('@User42 ')) === clock && parseState(rec()).accepted === T0);
clock += DAY;
check('beta: suggestion with the display name is credited', (await credited('player 42', '/suggest')) === clock);
D.readFails = true;
check('beta: Discord down -> the report itself still goes through', (await send(req(body()), be())).status === 200);

// the weekly check
const cfg = { guild: 'G1', role: B.role, channel: B.channel, apply: B.apply, forums: ['9000010', '9000011'] };
const out = [];
const week = (now, dry = false) => { clock = now; return betaRun(betaClient('BOT-SECRET', globalThis.fetch, async () => {}), cfg, { now, dry, log: (l) => out.push(l) }); };
check('decide: 29 days keep, 30 remind, 13 days later keep, 14 end', decide({ accepted: T0 }, 0, T0 + 29 * DAY) === 'keep' && decide({ accepted: T0 }, 0, T0 + 30 * DAY) === 'remind'
  && decide({ accepted: T0, reminded: T0 + 30 * DAY }, 0, T0 + 43 * DAY) === 'keep' && decide({ accepted: T0, reminded: T0 + 30 * DAY }, 0, T0 + 44 * DAY) === 'end');
check('decide: a report after the reminder keeps the role', decide({ accepted: T0, reminded: T0 + 30 * DAY }, T0 + 40 * DAY, T0 + 44 * DAY) === 'keep');
const fresh = async (id = '42') => { reset(); clock = T0; await isend(await ireq(applyForm(id)), be()); await isend(await ireq(click(rec(), 'ok', who('1', ADMIN))), be()); D.clicked = null; };
await fresh();
let sum = await week(T0 + 20 * DAY);
check('week: new tester left alone', sum.testers === 1 && !sum.reminded && !sum.ended && D.dms.length === 0);
sum = await week(T0 + 31 * DAY, true);
check('week: dry run changes nothing', sum.reminded === 1 && D.dms.length === 0 && !parseState(rec()).reminded);
sum = await week(T0 + 31 * DAY);
check('week: quiet for a month -> one reminder', sum.reminded === 1 && D.dms.length === 1 && parseState(rec()).reminded === T0 + 31 * DAY && D.members[42].includes(B.role));
sum = await week(T0 + 38 * DAY);
check('week: no second reminder', !sum.reminded && !sum.ended && D.dms.length === 1);
D.active = [{ id: idAt(T0 + 40 * DAY), parent_id: '9000010', owner_id: '42' }];
sum = await week(T0 + 45 * DAY);
check('week: a bug report after the reminder keeps the role', sum.reported === 1 && !sum.ended && D.members[42].includes(B.role));
D.active = [];
sum = await week(T0 + 52 * DAY);
check('week: still nothing 14+ days after the reminder -> role ends', sum.ended === 1 && !D.members[42].includes(B.role) && /Ended/.test(rec().content) && parseState(rec()).ended && D.dms.length === 2);
sum = await week(T0 + 59 * DAY);
check('week: an ended tester is not touched again', sum.testers === 0 && D.dms.length === 2);
await isend(await ireq(applyForm('42')), be());
check('week: ended -> can apply again at once', D.msgs[B.apply].some((q) => parseState(q).applied === clock && !parseState(q).accepted));

await fresh();
const fb = { id: idAt(T0 + 5 * DAY), parent_id: B.channel, owner_id: 'BOT', last_message_id: idAt(T0 + 25 * DAY), thread_metadata: { archive_timestamp: new Date((T0 + 27 * DAY) * 1000).toISOString() } };
D.archived[B.channel] = [fb]; D.msgs[fb.id] = [{ id: idAt(T0 + 25 * DAY), author: { id: '42' }, content: '' }];
sum = await week(T0 + 40 * DAY);
check('week: a comment in a closed feedback thread counts', sum.reported === 1 && sum.reminded === 0);
await fresh(); D.dmOpen = false;
sum = await week(T0 + 31 * DAY);
check('week: closed DMs -> reminded in the testers channel', sum.reminded === 1 && D.msgs[B.channel].some((q) => q.content.startsWith('<@42> Hey') && q.allowed_mentions.users[0] === '42'));
await fresh(); D.members[42] = [];
sum = await week(T0 + 5 * DAY);
check('week: role taken away by hand -> record closed, no message', sum.gone === 1 && D.dms.length === 0 && /by hand/.test(rec().content));
await fresh(); delete D.members[42];
sum = await week(T0 + 5 * DAY);
check('week: left the server -> record closed', sum.gone === 1 && /left the server/.test(rec().content));
await fresh(); const before = JSON.stringify(D.msgs); D.readFails = true;
let threw = false; try { await week(T0 + 60 * DAY); } catch { threw = true; }
check('week: Discord unreadable -> stops, nobody loses the role', threw && D.members[42].includes(B.role) && JSON.stringify(D.msgs) === before && D.dms.length === 0);
let tries = 0; const slow = betaClient('X', async () => (++tries < 3 ? Response.json({ retry_after: 0.01 }, { status: 429 }) : Response.json({ ok: 1 })), async () => {});
check('week: waits and retries when Discord says slow down', (await slow('GET', '/x')).ok && tries === 3);
check('week: the public log has only counts', out.length > 5 && out.every((l) => !/42|user|Player/.test(l.replace(/: \d+/g, ''))), out.at(-1));
Date.now = realNow;

const readText = async (rel) => (await import('node:fs')).readFileSync(new URL(rel, import.meta.url), 'utf8');
const idsIn = (t, re) => [...t.matchAll(re)].map((m) => m[1]);
const [wj, act, bld] = [await readText('./worker.js'), await readText('../../.github/workflows/discord-beta-activity.yml'), await readText('../../.github/workflows/discord-beta-build.yml')];
const [dRole, dChannel, dApply] = /BETA_DEFAULTS = \{ role: '(\d{17,20})', channel: '(\d{17,20})', apply: '(\d{17,20})' \}/.exec(wj)?.slice(1) || [];
check('beta: the same ids in the worker and both workflows', dRole && [act, bld].every((t) => idsIn(t, /BETA_ROLE_ID: '(\d+)'/g).join() === dRole
  && idsIn(t, /BETA_CHANNEL_ID: '(\d+)'/g).join() === dChannel) && idsIn(act, /BETA_APPLY_CHANNEL_ID: '(\d+)'/g).join() === dApply);
check('commands.json: every command is handled', JSON.parse(await readText('./commands.json')).every((c) => wj.includes(`'${c.name}'`)));

check('worker.js is ASCII only (survives any copy / paste encoding)', ![...(await import('node:fs')).readFileSync(new URL('./worker.js', import.meta.url), 'utf8')].some((c) => c.charCodeAt(0) > 127));
check('interactions: token never logged', !logs.some((l) => l.includes('BOT-SECRET') || l.includes('ITOKEN')));

console.log = realLog;
console.log(`${passed} passed, ${failed} failed`);
process.exit(failed ? 1 : 0);

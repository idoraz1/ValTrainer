// ValTrainer bug-report relay: Cloudflare Worker (ES modules, zero dependencies).
//
// Receives in-app bug reports (POST /report) from the ValTrainer desktop client,
// validates and sanitises them, and posts them as a new thread in a Discord forum
// channel via a webhook. The webhook URL lives ONLY in the DISCORD_WEBHOOK_URL
// secret; it is never returned to clients or written to logs.
//
// Bindings / variables (all set in the Cloudflare dashboard):
//   DISCORD_WEBHOOK_URL  secret, required
//   RATE                 KV namespace, optional (falls back to per-isolate memory)
//   MAX_PER_HOUR         plain var, optional, reports per IP per rolling hour (default 5)
//   BUG_TAG_ID           plain var, optional, forum tag id(s) applied to each new post (comma-separated, max 5)
//
// Feature suggestions (POST /suggest, from the app's "Suggest a feature" form) go to the #suggestions forum:
//   DISCORD_SUGGEST_WEBHOOK_URL  secret, required for /suggest (a webhook of the #suggestions forum)
//   SUGGEST_TAG_ID               plain var, optional, tag id(s) for every suggestion (e.g. "Open")
//   SUGGEST_CATEGORY_TAGS        plain var, optional, "drill:<id>,agent:<id>,map:<id>,coach:<id>,ui:<id>"
//                                (the category the player picked -> that forum tag)
//
// Moderator commands /close and /reopen (POST /interactions, see "moderator commands" below):
//   DISCORD_PUBLIC_KEY           plain var, the Discord application's public key (checks Discord's signature)
//   DISCORD_BOT_TOKEN            secret, the bug-tracker bot's token (reads, re-tags and closes the post)
//
// Supporter role /supporter email:<the email you donated with> (everyone, answer only they see):
//   SUPPORTER_API                plain var, optional, the supporter server's ?discord endpoint (default below)
//   SUPPORTER_ROLE_ID            plain var, optional, the role to give (default: the server's role named "Supporter")
//   The bot needs Manage Roles, and its own role must sit above the Supporter role.
//
// Beta testers /beta-tester (everyone): a form -> a post in the private applications channel with Accept / Decline:
//   BETA_ROLE_ID, BETA_CHANNEL_ID, BETA_APPLY_CHANNEL_ID   plain vars, optional (defaults below)
//   Who keeps the role is checked weekly by .github/workflows/discord-beta-activity.yml (beta-activity.mjs).

const MAX_BODY = 32 * 1024;          // bytes
const HOUR_MS = 3600 * 1000;
const GLOBAL_PER_DAY = 200;
const EMBED_COLOR = 16729685;
const ZWSP = '\u200B';
const APP_FIELDS = ['install', 'os', 'cpu', 'ram_gb', 'gpu', 'gpu_type', 'renderer', 'driver',
  'display', 'window_mode', 'fps_cap', 'graphics'];
const CTX_FIELDS = ['screen', 'mode', 'uptime_s'];

class BadRequest extends Error {}

// ---------- responses ----------
const json = (status, obj, headers = {}) => new Response(JSON.stringify(obj), {
  status, headers: { 'content-type': 'application/json; charset=utf-8', ...headers } });
const text = (status, body) => new Response(body, {
  status, headers: { 'content-type': 'text/plain; charset=utf-8' } });
const bad = (error) => json(400, { ok: false, error });
const tooLarge = () => json(413, { ok: false, error: 'too large' });

// ---------- text hygiene ----------
// Normalise newlines and drop C0/C1 control chars (keeping \n and \t) plus bidi overrides.
const stripControl = (s) => s.replace(/\r\n?/g, '\n')
  .replace(/[\u0000-\u0008\u000B-\u001F\u007F-\u009F\u202A-\u202E\u2066-\u2069]/g, '');

// Text Discord will render: defuse every mention (@everyone, @here, <@id>, <@&id>) with a
// zero-width space after "@", break masked links ([text](url)) so a link always shows its real
// address, wrap bare URLs in <> so they get no preview, and collapse floods of more than 3 blank
// lines down to 3.
const clean = (s) => stripControl(s).replace(/@/g, '@' + ZWSP)
  .replace(/\]\(/g, ']' + ZWSP + '(')
  .replace(/<?(https?:\/\/[^\s<>()]+)>?/gi, '<$1>')
  .replace(/\n(?:[ \t]*\n){4,}/g, '\n\n\n\n').trim();

// Truncate to max chars with an ellipsis, never splitting a surrogate pair.
function trunc(s, max) {
  if (s.length <= max) return s;
  let cut = s.slice(0, Math.max(0, max - 1));
  if (/[\uD800-\uDBFF]$/.test(cut)) cut = cut.slice(0, -1);
  return cut.trimEnd() + '\u2026';
}

// ---------- validation ----------
// Read one scalar field as a string. min > 0 makes it required. Numbers/booleans are
// accepted and stringified; anything else (objects, arrays) is rejected.
function field(obj, key, max, label, min = 0) {
  let v = obj ? obj[key] : undefined;
  if (typeof v === 'number' && Number.isFinite(v)) v = String(v);
  else if (typeof v === 'boolean') v = String(v);
  if (v === undefined || v === null || v === '') {
    if (min > 0) throw new BadRequest(`missing ${label}`);
    return '';
  }
  if (typeof v !== 'string') throw new BadRequest(`${label} must be a string`);
  if (v.length > max) throw new BadRequest(`${label} too long`);
  if (v.trim().length < min) throw new BadRequest(`${label} too short`);
  return v;
}

function validate(b) {
  if (!b || typeof b !== 'object' || Array.isArray(b)) throw new BadRequest('body must be an object');
  if (b.schema !== 1) throw new BadRequest('unsupported schema');
  for (const k of ['app', 'context', 'settings', 'report']) {
    if (b[k] != null && (typeof b[k] !== 'object' || Array.isArray(b[k]))) throw new BadRequest(`${k} must be an object`);
  }
  const app = { version: field(b.app, 'version', 32, 'app.version', 1) };
  for (const k of APP_FIELDS) app[k] = field(b.app, k, 120, `app.${k}`);
  const ctx = {};
  for (const k of CTX_FIELDS) ctx[k] = field(b.context, k, 120, `context.${k}`);
  const rep = {
    title: field(b.report, 'title', 100, 'report.title', 3),
    what: field(b.report, 'what', 1500, 'report.what', 10),
    steps: field(b.report, 'steps', 1500, 'report.steps'),
    expected: field(b.report, 'expected', 1500, 'report.expected'),
    contact: field(b.report, 'contact', 64, 'report.contact'),
  };
  const keys = Object.keys(b.settings || {});
  if (keys.length > 30) throw new BadRequest('too many settings');
  const settings = keys.map((k) => {
    if (k.length > 40) throw new BadRequest('settings key too long');
    return [k, field(b.settings, k, 120, 'settings value')];
  });
  const log = b.log_tail == null ? '' : b.log_tail;
  if (typeof log !== 'string') throw new BadRequest('log_tail must be a string');
  if (log.length > 16000) throw new BadRequest('log_tail too long');
  return { app, ctx, rep, settings, log };
}

// ---------- feature suggestions (POST /suggest -> #suggestions) ----------
const IDEA_CATEGORIES = ['drill', 'agent', 'map', 'coach', 'ui', 'other'];

function validateIdea(b) {
  if (!b || typeof b !== 'object' || Array.isArray(b)) throw new BadRequest('body must be an object');
  if (b.schema !== 1) throw new BadRequest('unsupported schema');
  for (const k of ['app', 'idea']) {
    if (b[k] != null && (typeof b[k] !== 'object' || Array.isArray(b[k]))) throw new BadRequest(`${k} must be an object`);
  }
  const app = { version: field(b.app, 'version', 32, 'app.version', 1), install: field(b.app, 'install', 120, 'app.install') };
  const idea = {
    title: field(b.idea, 'title', 100, 'idea.title', 3),
    what: field(b.idea, 'what', 1500, 'idea.what', 10),
    why: field(b.idea, 'why', 1500, 'idea.why'),
    category: field(b.idea, 'category', 16, 'idea.category'),
    contact: field(b.idea, 'contact', 64, 'idea.contact'),
  };
  if (idea.category && !IDEA_CATEGORIES.includes(idea.category)) throw new BadRequest('unknown idea.category');
  return { app, idea };
}

// "drill:123,agent:456" -> the forum tag id for a category (optional; unknown -> none).
function categoryTag(env, category) {
  for (const pair of String(env.SUGGEST_CATEGORY_TAGS || '').split(',')) {
    const [k, v] = pair.split(':').map((s) => (s || '').trim());
    if (k === category && /^\d{5,25}$/.test(v)) return v;
  }
  return null;
}

function buildIdeaPayload(r, env) {
  const { app, idea } = r;
  const label = { drill: 'New drill', agent: 'Agent', map: 'Map', coach: 'Coach', ui: 'UI / settings', other: 'Other' }[idea.category] || '';
  const fields = [['Why', idea.why], ['Category', label, true], ['Contact', idea.contact, true],
    ['App', [`v${app.version}`, app.install].filter(Boolean).join(' \u00B7 '), true]];
  const embedFields = [];
  for (const [name, raw, inline = false] of fields) {
    const value = trunc(clean(raw), 1024);
    if (value) embedFields.push({ name, value, inline });
  }
  const payload = {
    thread_name: trunc(clean(idea.title).replace(/\s+/g, ' '), 100),
    username: 'ValTrainer Suggestions',
    content: trunc(clean(idea.what), 2000),
    allowed_mentions: { parse: [] },
    embeds: [{ title: trunc(clean(idea.title).replace(/\s+/g, ' '), 256), color: EMBED_COLOR, fields: embedFields, timestamp: new Date().toISOString() }],
  };
  const tagIds = String(env.SUGGEST_TAG_ID || '').split(',').map((s) => s.trim()).filter((s) => /^\d{5,25}$/.test(s));
  const cat = categoryTag(env, idea.category);
  if (cat) tagIds.push(cat);
  if (tagIds.length) payload.applied_tags = [...new Set(tagIds)].slice(0, 5);
  return payload;
}

// ---------- rate limiting ----------
// Per-isolate fallback with the same get/put shape as a KV namespace.
const memMap = new Map();
const memKV = {
  async get(k) { const e = memMap.get(k); return e && e.exp > Date.now() ? e.v : null; },
  async put(k, v, o = {}) { memMap.set(k, { v, exp: Date.now() + (o.expirationTtl || 86400) * 1000 }); },
};

// Rate-limit keys use a truncated SHA-256 of the IP, so raw addresses are never stored.
async function hashIp(ip) {
  const d = await crypto.subtle.digest('SHA-256', new TextEncoder().encode('valtrainer-relay:' + ip));
  return [...new Uint8Array(d).slice(0, 12)].map((x) => x.toString(16).padStart(2, '0')).join('');
}

// Returns 0 if allowed (and records the hit), otherwise seconds until a retry can succeed.
// KV is eventually consistent, so limits are approximate across edge locations: fine here.
async function rateLimit(store, ip, perHour) {
  const now = Date.now();
  const day = new Date(now).toISOString().slice(0, 10);
  const dayKey = `day:${day}`, ipKey = `ip:${ip}`;
  const dayCount = Number(await store.get(dayKey)) || 0;
  if (dayCount >= GLOBAL_PER_DAY) {
    return Math.max(1, Math.ceil((Date.parse(`${day}T00:00:00Z`) + 24 * HOUR_MS - now) / 1000));
  }
  let hits = [];
  try { hits = JSON.parse((await store.get(ipKey)) || '[]'); } catch { /* corrupt entry: reset */ }
  hits = (Array.isArray(hits) ? hits : []).filter((t) => typeof t === 'number' && t > now - HOUR_MS);
  if (hits.length >= perHour) return Math.max(1, Math.ceil((hits[0] + HOUR_MS - now) / 1000));
  hits.push(now);
  await Promise.all([
    store.put(ipKey, JSON.stringify(hits), { expirationTtl: 3600 }),
    store.put(dayKey, String(dayCount + 1), { expirationTtl: 2 * 86400 }),
  ]);
  return 0;
}

async function limit(kv, ip, perHour) {
  if (kv) {
    try { return await rateLimit(kv, ip, perHour); }
    catch (e) { console.log(`KV rate limit failed, using memory: ${e && e.message}`); }
  }
  return rateLimit(memKV, ip, perHour);
}

// ---------- Discord message ----------
function buildPayload(r, env) {
  const { app, ctx, rep } = r;
  const join = (...parts) => parts.filter(Boolean).join(' \u00B7 ');
  const settingsText = r.settings.map(([k, v]) => `${k}=${v}`).join('\n');
  const fields = [
    ['Steps', rep.steps], ['Expected', rep.expected], ['Contact', rep.contact, true],
    ['App', join(`v${app.version}`, app.install), true],
    ['Context', join(ctx.screen, ctx.mode, ctx.uptime_s && `up ${ctx.uptime_s}s`), true],
    ['System', join(app.os, app.cpu, app.ram_gb && `${app.ram_gb} GB RAM`)],
    ['GPU', join(app.gpu, app.gpu_type, app.renderer, app.driver)],
    ['Display', join(app.display, app.window_mode, app.fps_cap && `cap ${app.fps_cap}`, app.graphics)],
    ['Settings', settingsText],   // last, so it is the one squeezed by the 6000-char budget
  ];

  const title = trunc(clean(rep.title).replace(/\s+/g, ' '), 256);
  let budget = 6000 - title.length - 32;     // Discord total-embed limit, with headroom
  let settingsCut = false;
  const embedFields = [];
  for (const [name, raw, inline = false] of fields) {
    const value = clean(raw);
    if (!value) continue;                     // Discord rejects empty field values
    const max = Math.min(1024, budget - name.length);
    const v = max >= 16 ? trunc(value, max) : '';
    if (name === 'Settings' && v !== value) settingsCut = true;
    if (!v) continue;
    embedFields.push({ name, value: v, inline });
    budget -= name.length + v.length;
  }

  let log = stripControl(r.log).trim();
  if (settingsCut) {
    log = `--- settings (full) ---\n${stripControl(settingsText)}\n` + (log ? `\n--- log tail ---\n${log}` : '');
  }

  const payload = {
    thread_name: trunc(clean(`v${app.version}: ${rep.title}`).replace(/\s+/g, ' '), 100),
    username: 'ValTrainer Bug Reports',
    content: trunc(clean(rep.what), 2000),
    allowed_mentions: { parse: [] },
    embeds: [{ title, color: EMBED_COLOR, fields: embedFields, timestamp: new Date().toISOString() }],
  };
  // One or more forum tag ids (comma-separated, max 5): e.g. the "Open" status tag plus a category.
  const tagIds = String(env.BUG_TAG_ID || '').split(',').map(s => s.trim()).filter(s => /^\d{5,25}$/.test(s));
  if (tagIds.length) payload.applied_tags = [...new Set(tagIds)].slice(0, 5);
  if (log) payload.attachments = [{ id: 0, filename: 'log.txt' }];
  return { payload, log };
}

// Posts as multipart/form-data with ?wait=true. Returns the thread/message id, or null on failure.
async function postToDiscord(webhook, payload, log) {
  try {
    const url = new URL(webhook);
    url.searchParams.set('wait', 'true');
    const form = new FormData();
    form.append('payload_json', JSON.stringify(payload));
    if (log) form.append('files[0]', new Blob([log], { type: 'text/plain; charset=utf-8' }), 'log.txt');
    const res = await fetch(url.toString(), { method: 'POST', body: form });
    if (!res.ok) {
      const detail = (await res.text().catch(() => '')).slice(0, 200);
      console.log(`discord rejected report: HTTP ${res.status} ${detail}`);  // owner logs only
      return null;
    }
    const msg = await res.json().catch(() => ({}));
    return String(msg.channel_id || msg.id || '');   // forum post: channel_id is the new thread
  } catch (e) {
    console.log(`discord request failed: ${e && e.name}`);
    return null;
  }
}

// ---------- moderator commands (POST /interactions: the Discord app's "Interactions Endpoint URL") ----------
// /close status:<Fixed | Won't fix | Can't reproduce | Added | Not planned | Duplicate | Custom> [reason] and
// /reopen [reason], used inside a
// #bug-reports or #suggestions post: the same as the release bot does (a reply, the status tag swapped, the post
// closed). Only members with Manage Posts (= Manage Threads) or Administrator see them (commands.json registers them
// with that default permission) and the Worker checks it again. Registered by .github/workflows/discord-commands.yml.
const DISCORD_API = 'https://discord.com/api/v10';
const MANAGE_THREADS = 1n << 34n, ADMINISTRATOR = 1n << 3n;
// Every status tag of both forums: a new status replaces whichever of these the post has (category tags stay).
const STATUS_TAGS = ['open', 'in progress', 'planned', 'fixed', "won't fix", "can't reproduce", 'added', 'done', 'not planned',
  'duplicate', 'closed'];
const STATUSES = {
  fixed: { tags: ['fixed'], head: '\u2705 **Fixed**', tail: 'Still happening after updating? Reply here and this post reopens.' },
  wontfix: { tags: ["won't fix"], head: "\uD83D\uDEAB **Won't fix**", tail: 'Questions? Reply here and this post reopens.' },
  cantrepro: { tags: ["can't reproduce"], head: "\uD83D\uDD0D **Can't reproduce**",
    tail: 'Still happening? Reply with more details (steps, a screenshot, godot.log) and this post reopens.' },
  added: { tags: ['added', 'done'], head: '\u2728 **Added**', tail: 'Thanks for the idea! Not quite what you meant? Reply here and this post reopens.' },
  notplanned: { tags: ['not planned'], head: '\uD83D\uDEAB **Not planned**', tail: 'Thanks for the idea! Reply here to talk about it, and this post reopens.' },
  // Duplicate / Custom fit both forums. Their tags are optional: without a "Duplicate" / "Closed" tag in the forum the
  // post keeps its tags and only gets the reply and closed. Custom needs the reason (it's the whole message).
  duplicate: { tags: ['duplicate'], optionalTag: true, head: '\uD83D\uDD01 **Duplicate**',
    tail: 'Follow the other post for updates. If yours is different, reply here and this post reopens.' },
  custom: { tags: ['closed'], optionalTag: true, needsReason: true, head: '\uD83D\uDD12 **Closed**', tail: 'Questions? Reply here and this post reopens.' },
  open: { tags: ['open'], head: '\uD83D\uDD04 **Reopened**', tail: '', reopen: true },
};
// "Won't Fix" -> "won't fix": tag names compared without case, emoji or curly apostrophes.
const tagName = (s) => String(s || '').toLowerCase().replace(/[\u2019`]/g, "'").replace(/[^a-z' ]/g, '').replace(/\s+/g, ' ').trim();

const hexBytes = (h) => (/^(?:[0-9a-f]{2})+$/i.test(h) ? new Uint8Array(h.match(/../g).map((b) => parseInt(b, 16))) : null);

// Discord signs every interaction (Ed25519 over timestamp + body); unsigned or forged requests get 401.
async function verifyDiscord(request, env, buf) {
  const sig = hexBytes(request.headers.get('x-signature-ed25519') || '');
  const ts = request.headers.get('x-signature-timestamp') || '';
  const key = hexBytes(String(env.DISCORD_PUBLIC_KEY || '').trim());
  if (!sig || sig.length !== 64 || !ts || !key || key.length !== 32) return false;
  const t = new TextEncoder().encode(ts);
  const msg = new Uint8Array(t.length + buf.byteLength);
  msg.set(t); msg.set(new Uint8Array(buf), t.length);
  for (const alg of [{ name: 'Ed25519' }, { name: 'NODE-ED25519', namedCurve: 'NODE-ED25519' }]) {
    try {
      const k = await crypto.subtle.importKey('raw', key, alg, false, ['verify']);
      return await crypto.subtle.verify(alg, k, sig, msg);
    } catch { /* older Workers runtime: try the NODE-ED25519 name */ }
  }
  return false;
}

async function handleInteraction(request, env, ctx) {
  const buf = await request.arrayBuffer();
  if (buf.byteLength > MAX_BODY) return tooLarge();
  if (!(await verifyDiscord(request, env, buf))) return text(401, 'invalid request signature');
  let i;
  try { i = JSON.parse(new TextDecoder().decode(buf)); } catch { return bad('invalid JSON'); }
  if (i.type === 1) return json(200, { type: 1 });   // PING (Discord checks the endpoint with it)
  const cid = String((i.data && i.data.custom_id) || '');
  if ((i.type === 3 || i.type === 5) && cid.startsWith('beta:')) return betaInteraction(i, env, ctx, cid);
  if (i.type !== 2) return bad('unsupported interaction');
  // Only the moderator sees these answers (ephemeral).
  const say = (content) => json(200, { type: 4, data: { content, flags: 64, allowed_mentions: { parse: [] } } });
  const name = i.data && i.data.name;
  if (name === 'supporter') {
    if (!i.guild_id || !i.member) return say('Use this in the ValTrainer server.');
    if (!env.DISCORD_BOT_TOKEN) return say("The Supporter role can't be given yet: the bot's token isn't set.");
    const sigHeaders = { 'x-signature-ed25519': request.headers.get('x-signature-ed25519') || '',
      'x-signature-timestamp': request.headers.get('x-signature-timestamp') || '' };
    const work = giveSupporter(i, env, buf, sigHeaders);
    if (ctx && ctx.waitUntil) ctx.waitUntil(work); else await work;
    return json(200, { type: 5, data: { flags: 64 } });   // "thinking...", only they see it
  }
  if (name === 'beta-tester') {
    if (!i.guild_id || !i.member) return say('Use this in the ValTrainer server.');
    if ((i.member.roles || []).includes(betaIds(env).role)) return say(`You're already a beta tester. New versions are posted in <#${betaIds(env).channel}>.`);
    return json(200, { type: 9, data: BETA_FORM });
  }
  if (name !== 'close' && name !== 'reopen') return say('Unknown command.');
  let perms = 0n;
  try { perms = BigInt((i.member && i.member.permissions) || '0'); } catch { /* not a number: no permissions */ }
  if (!(perms & (MANAGE_THREADS | ADMINISTRATOR))) return say('Only moderators can use this.');
  if (!env.DISCORD_BOT_TOKEN) {
    console.log('DISCORD_BOT_TOKEN secret is not set');
    return say("The relay can't change posts yet: its DISCORD_BOT_TOKEN secret isn't set.");
  }
  const ch = i.channel || {};
  if (ch.type !== 11 && ch.type !== 12) return say('Use this inside a #bug-reports or #suggestions post.');
  const opt = (n) => ((i.data.options || []).find((o) => o.name === n) || {}).value;
  const key = name === 'reopen' ? 'open' : String(opt('status') || '');
  if (!STATUSES[key]) return say('Unknown status.');
  // "reason" (older registrations called it "note")
  const note = trunc(clean(String(opt('reason') || opt('note') || '')), 500);
  if (STATUSES[key].needsReason && !note) return say('Custom needs a reason: write it in the `reason` option.');
  // lock: a "permanent" close. Replies can't reopen a locked post, only a moderator (/reopen unlocks).
  const lock = key !== 'open' && opt('lock') === true;
  const work = applyStatus(i, env, key, note, lock);
  if (ctx && ctx.waitUntil) ctx.waitUntil(work); else await work;
  return json(200, { type: 5 });   // public "ValTrainer is thinking...", filled in by applyStatus
}

// Reads the post and its forum, then: the reply (edits the deferred answer), new tags and archived (= closed).
// Anything that goes wrong replaces the public answer with a note only the moderator sees.
async function applyStatus(i, env, key, note, lock = false) {
  const s = STATUSES[key];
  const threadId = (i.channel && i.channel.id) || i.channel_id;
  const hook = `${DISCORD_API}/webhooks/${i.application_id}/${i.token}`;
  const jsonInit = (method, body) => ({ method, headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) });
  const bot = (method, path, body) => fetch(DISCORD_API + path, {
    method,
    headers: { authorization: `Bot ${env.DISCORD_BOT_TOKEN}`, 'content-type': 'application/json',
      'user-agent': 'DiscordBot (https://github.com/idoraz1/ValTrainer, 1)' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const privately = (content) => fetch(hook, jsonInit('POST', { content, flags: 64, allowed_mentions: { parse: [] } })).catch(() => {});
  const fail = async (content) => {
    await fetch(`${hook}/messages/@original`, { method: 'DELETE' }).catch(() => {});
    await privately(content);
  };
  try {
    const tr = await bot('GET', `/channels/${threadId}`);
    if (!tr.ok) return fail(`Couldn't read this post (HTTP ${tr.status}). Does the bot have View Channel here?`);
    const thread = await tr.json();
    const fr = await bot('GET', `/channels/${thread.parent_id}`);
    if (!fr.ok) return fail(`Couldn't read this forum (HTTP ${fr.status}).`);
    const forum = await fr.json();
    if (forum.type !== 15) return fail('Use this inside a #bug-reports or #suggestions post.');
    const tags = forum.available_tags || [];
    const target = s.tags.map((n) => tags.find((t) => tagName(t.name) === n)).find(Boolean);
    if (!target && !s.optionalTag) return fail(`#${forum.name} has no "${s.tags[0]}" tag, so that status doesn't fit this post.`);
    const drop = new Set(tags.filter((t) => STATUS_TAGS.includes(tagName(t.name))).map((t) => t.id));
    const applied = target
      ? [...new Set([target.id, ...(thread.applied_tags || []).filter((id) => !drop.has(id))])].slice(0, 5)
      : (thread.applied_tags || []);

    const by = i.member && i.member.user && /^\d+$/.test(i.member.user.id) ? ` \u00B7 by <@${i.member.user.id}>` : '';
    const tail = lock ? 'This post is locked: only a moderator can reopen it.' : s.tail;
    const content = [s.head + by, note, tail].filter(Boolean).join('\n');
    const ed = await fetch(`${hook}/messages/@original`, jsonInit('PATCH', { content, allowed_mentions: { parse: [] } }));
    if (!ed.ok) console.log(`interaction reply failed: HTTP ${ed.status}`);
    // after the reply: a message in a closed post would reopen it
    const change = { applied_tags: applied, archived: !s.reopen };
    if (lock || s.reopen) change.locked = lock;   // /reopen also unlocks
    const pr = await bot('PATCH', `/channels/${threadId}`, change);
    if (!pr.ok) {
      console.log(`thread update failed: HTTP ${pr.status}`);
      await privately(`Replied, but changing the tags / ${s.reopen ? 'reopening' : 'closing'} failed (HTTP ${pr.status}). Does the bot have Manage Posts here?`);
    }
  } catch (e) {
    console.log(`interaction failed: ${e && e.message}`);
    await fail('Something went wrong, nothing was changed.');
  }
}

// ---------- /supporter: the Supporter role for donors ----------
// The supporter server (Supabase, tools/supporter/server) checks the email against real Ko-fi / Buy Me a Coffee payments
// and links that payment to this Discord account (one account per payment). It trusts the request because the Worker
// forwards Discord's own signed interaction unchanged, so no secret is shared. Then the bot gives the role.
const SUPPORTER_API_DEFAULT = 'https://ktnsibbyxctiktqmjnxk.supabase.co/functions/v1/supporter-webhook?discord';
const SUPPORTER_ERRORS = {
  not_found: "I couldn't find a donation with that email. Use the email you paid with on Buy Me a Coffee or Ko-fi "
    + '(it can take a minute after paying). Still stuck? Ask a moderator.',
  linked_elsewhere: 'That donation is already linked to another Discord account. If that was a mistake, ask a moderator.',
  rate_limited: 'Too many tries. Please wait an hour and try again.',
  bad_email: "That doesn't look like an email address.",
};

async function giveSupporter(i, env, buf, sigHeaders) {
  const hook = `${DISCORD_API}/webhooks/${i.application_id}/${i.token}/messages/@original`;
  const answer = (content) => fetch(hook, { method: 'PATCH', headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ content, allowed_mentions: { parse: [] } }) }).catch(() => {});
  const bot = (method, path, extra = {}) => fetch(DISCORD_API + path, {
    method,
    headers: { authorization: `Bot ${env.DISCORD_BOT_TOKEN}`, 'user-agent': 'DiscordBot (https://github.com/idoraz1/ValTrainer, 1)', ...extra },
  });
  try {
    const r = await fetch(String(env.SUPPORTER_API || SUPPORTER_API_DEFAULT), {
      method: 'POST', headers: { 'content-type': 'application/json', ...sigHeaders }, body: buf });
    let res = {};
    try { res = await r.json(); } catch { /* not JSON */ }
    if (!res.ok) {
      if (!SUPPORTER_ERRORS[res.error]) console.log(`supporter check failed: HTTP ${r.status} ${res.error || ''}`);
      return answer(SUPPORTER_ERRORS[res.error] || 'Something went wrong checking your donation. Please try again later.');
    }
    let roleId = /^\d+$/.test(String(env.SUPPORTER_ROLE_ID || '')) ? String(env.SUPPORTER_ROLE_ID) : '';
    if (!roleId) {
      const rr = await bot('GET', `/guilds/${i.guild_id}/roles`);
      const roles = rr.ok ? await rr.json() : [];
      const role = roles.find((x) => !x.managed && tagName(x.name) === 'supporter');
      if (!role) { console.log('no Supporter role'); return answer('Your donation is confirmed, but this server has no Supporter role yet. A moderator will add it.'); }
      roleId = role.id;
    }
    const user = i.member.user.id;
    const pr = await bot('PUT', `/guilds/${i.guild_id}/members/${user}/roles/${roleId}`,
      { 'x-audit-log-reason': encodeURIComponent('Donation confirmed (/supporter)') });
    if (!pr.ok) {
      console.log(`add role failed: HTTP ${pr.status}`);
      return answer("Your donation is confirmed, but I couldn't give you the role (the bot needs Manage Roles above Supporter). A moderator will add it.");
    }
    return answer('\u2615 Thank you for supporting ValTrainer! You now have the **Supporter** role.');
  } catch (e) {
    console.log(`supporter failed: ${e && e.message}`);
    return answer('Something went wrong checking your donation. Please try again later.');
  }
}

// ---------- /beta-tester: apply, accept, keep the role ----------
// The application post in the private channel is also the tester's record, so no database is needed. The state sits in
// the embed's footer ("id 42 | accepted 1766700000 | report 1767000000") and the names in its author line
// ("username / Display name"). beta-activity.mjs reads and updates the same record every week: keep both in step.
// The Beta Tester role, #beta-testers and #beta-applications (ids aren't secret; the workflows use the same ones).
const BETA_DEFAULTS = { role: '1586387568545767534', channel: '1586387828328112279', apply: '1586387932904956004' };
const MANAGE_ROLES = 1n << 28n;
const BETA_REAPPLY_DAYS = 14;        // after a "no"
const DAY_S = 86400;
const nowS = () => Math.floor(Date.now() / 1000);
const numericId = (v, fallback) => (/^\d{5,25}$/.test(String(v || '')) ? String(v) : fallback);
const betaIds = (env) => ({ role: numericId(env.BETA_ROLE_ID, BETA_DEFAULTS.role),
  channel: numericId(env.BETA_CHANNEL_ID, BETA_DEFAULTS.channel), apply: numericId(env.BETA_APPLY_CHANNEL_ID, BETA_DEFAULTS.apply) });

const betaField = (id, label, description, style, min, max, required) => ({ type: 18, label, description,
  component: { type: 4, custom_id: id, style, max_length: max, required, ...(min ? { min_length: min } : {}) } });
const BETA_FORM = {
  custom_id: 'beta:form', title: 'Become a beta tester',
  components: [
    { type: 10, content: 'You get new versions early and tell us what works and what breaks. To keep the role, send about '
      + '**1 report a month**.' },
    betaField('plays', 'Your rank, and how often you play', 'VALORANT and ValTrainer, roughly.', 1, 2, 100, true),
    betaField('test', 'What would you like to test?', 'Drills, maps, the coach, performance... whatever you use most.', 2, 10, 600, true),
    betaField('pc', 'Your PC', 'Graphics card, screen resolution and Hz.', 1, 0, 150, false),
  ],
};

const betaState = (msg) => {
  const e = (msg && msg.embeds && msg.embeds[0]) || {};
  const out = { names: String((e.author && e.author.name) || '').split(' / ') };
  for (const part of String((e.footer && e.footer.text) || '').split(' | ')) {
    const m = /^([a-z]+) (\d+)$/.exec(part.trim());
    if (m) out[m[1]] = m[1] === 'id' ? m[2] : Number(m[2]);
  }
  return out;
};
const betaFooter = (st) => ({ text: ['id', 'applied', 'declined', 'accepted', 'report', 'reminded', 'ended']
  .filter((k) => st[k]).map((k) => `${k} ${st[k]}`).join(' | ') });

const botCall = (env, method, path, body, reason) => fetch(DISCORD_API + path, {
  method,
  headers: { authorization: `Bot ${env.DISCORD_BOT_TOKEN}`, 'content-type': 'application/json',
    'user-agent': 'DiscordBot (https://github.com/idoraz1/ValTrainer, 1)',
    ...(reason ? { 'x-audit-log-reason': encodeURIComponent(reason) } : {}) },
  body: body === undefined ? undefined : JSON.stringify(body),
});
async function betaRecords(env) {
  const all = [];
  for (let page = 0, before = ''; page < 5; page++) {   // the newest 500 posts
    const r = await botCall(env, 'GET', `/channels/${betaIds(env).apply}/messages?limit=100${before}`);
    if (!r.ok) throw new Error(`reading the applications: HTTP ${r.status}`);
    const got = await r.json();
    all.push(...got);
    if (got.length < 100) break;
    before = `&before=${got[got.length - 1].id}`;
  }
  return all.map((msg) => ({ msg, st: betaState(msg) })).filter((x) => x.st.id);
}

async function betaInteraction(i, env, ctx, cid) {
  const say = (content) => json(200, { type: 4, data: { content, flags: 64, allowed_mentions: { parse: [] } } });
  if (!i.guild_id || !i.member) return say('Use this in the ValTrainer server.');
  if (!env.DISCORD_BOT_TOKEN) return say("Applications aren't set up yet: the bot's token isn't set.");
  const run = async (work, answer) => {
    if (ctx && ctx.waitUntil) ctx.waitUntil(work); else await work;
    return json(200, answer);
  };
  if (i.type === 5 && cid === 'beta:form') return run(betaApply(i, env), { type: 5, data: { flags: 64 } });
  const m = /^beta:(ok|no):(\d+)$/.exec(cid);
  if (i.type !== 3 || !m) return say('Unknown button.');
  let perms = 0n;
  try { perms = BigInt(i.member.permissions || '0'); } catch { /* not a number: no permissions */ }
  if (!(perms & (MANAGE_ROLES | ADMINISTRATOR))) return say('Only admins (Manage Roles) can answer applications.');
  return run(betaAnswer(i, env, m[1] === 'ok', m[2]), { type: 6 });   // the post is updated below
}

// The form was sent: one open application per person, then a post with Accept / Decline.
async function betaApply(i, env) {
  const hook = `${DISCORD_API}/webhooks/${i.application_id}/${i.token}/messages/@original`;
  const answer = (content) => fetch(hook, { method: 'PATCH', headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ content, allowed_mentions: { parse: [] } }) }).catch(() => {});
  try {
    const u = i.member.user, got = {};
    for (const c of i.data.components || []) if (c.component && c.component.custom_id) got[c.component.custom_id] = String(c.component.value || '');
    const mine = (await betaRecords(env)).filter((x) => x.st.id === u.id);
    if (mine.some((x) => x.st.applied && !x.st.accepted && !x.st.declined)) return answer("You've already applied. You'll hear from us soon!");
    const no = Math.max(0, ...mine.map((x) => x.st.declined || 0)) + BETA_REAPPLY_DAYS * DAY_S;
    if (no > nowS()) return answer(`You can apply again <t:${no}:R>.`);
    const fields = [['Rank / how often', got.plays], ['Wants to test', got.test], ['PC', got.pc]]
      .map(([name, v]) => ({ name, value: trunc(clean(v || ''), 1024) })).filter((f) => f.value);
    const names = [u.username, u.global_name].filter(Boolean).map((n) => stripControl(n).replace(/ \/ /g, ' ')).join(' / ');
    const r = await botCall(env, 'POST', `/channels/${betaIds(env).apply}/messages`, {
      content: `\uD83E\uDDEA <@${u.id}> wants to be a beta tester.`, allowed_mentions: { parse: [] },
      embeds: [{ author: { name: trunc(names, 256) }, color: EMBED_COLOR, fields, footer: betaFooter({ id: u.id, applied: nowS() }) }],
      components: [{ type: 1, components: [{ type: 2, style: 3, label: 'Accept', custom_id: `beta:ok:${u.id}` },
        { type: 2, style: 2, label: 'Decline', custom_id: `beta:no:${u.id}` }] }],
    });
    if (!r.ok) throw new Error(`posting the application: HTTP ${r.status}`);
    return answer("\u2705 Thanks, your application is in! You'll get a message here on Discord when it's answered.");
  } catch (e) {
    console.log(`beta application failed: ${e && e.message}`);
    return answer('Something went wrong and your application was not sent. Please try again later.');
  }
}

// A direct message; false when the person doesn't accept them.
async function betaDm(env, user, content) {
  const c = await botCall(env, 'POST', '/users/@me/channels', { recipient_id: user });
  if (!c.ok) return false;
  return (await botCall(env, 'POST', `/channels/${(await c.json()).id}/messages`, { content })).ok;
}

async function betaAnswer(i, env, accept, user) {
  const hook = `${DISCORD_API}/webhooks/${i.application_id}/${i.token}`;
  const send = (method, path, body) => fetch(hook + path, { method, headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ allowed_mentions: { parse: [] }, ...body }) });
  const privately = (content) => send('POST', '', { content, flags: 64 }).catch(() => {});
  try {
    const ids = betaIds(env), st = betaState(i.message), embed = i.message.embeds[0], at = nowS();
    if (st.id !== user || st.accepted || st.declined) return privately('This application was already answered.');
    if (accept) {
      const r = await botCall(env, 'PUT', `/guilds/${i.guild_id}/members/${user}/roles/${ids.role}`, undefined, 'Beta tester application accepted');
      if (!r.ok) {
        console.log(`beta role failed: HTTP ${r.status}`);
        return privately(r.status === 404 ? 'They left the server, so the role was not given.'
          : `Couldn't give the role (HTTP ${r.status}). The bot needs Manage Roles, and its role must be above Beta Tester.`);
      }
    }
    const ed = await send('PATCH', '/messages/@original', {
      content: `${accept ? '\u2705 **Accepted**' : '\uD83D\uDEAB **Declined**'}: <@${user}> \u00B7 by <@${i.member.user.id}> \u00B7 <t:${at}:D>`,
      embeds: [{ ...embed, footer: betaFooter({ ...st, [accept ? 'accepted' : 'declined']: at }) }], components: [] });
    if (!ed.ok) await privately(`Done, but this post couldn't be updated (HTTP ${ed.status}).`);
    if (!accept) {
      const told = await betaDm(env, user, 'Thanks for applying to test ValTrainer betas! We can\'t add you this time. '
        + `You can apply again in ${BETA_REAPPLY_DAYS} days with /beta-tester.`);
      if (!told) await privately("Declined. They don't accept direct messages, so they weren't told.");
      return undefined;
    }
    const w = await botCall(env, 'POST', `/channels/${ids.channel}/messages`, { allowed_mentions: { users: [user] },
      content: `\uD83E\uDDEA Welcome <@${user}>, you're a beta tester now!\n`
        + '\u2022 New test versions are posted here, each with its own feedback thread.\n'
        + '\u2022 Tell us what works and what breaks. About **1 report a month** keeps the role.\n'
        + '\u2022 What counts: a post in #bug-reports or #suggestions, a report from the app with your Discord name in it, '
        + 'or a comment in a feedback thread. "Tested it, all fine" counts too.' });
    if (!w.ok) await privately(`They have the role, but the welcome message failed (HTTP ${w.status}). Can the bot write in <#${ids.channel}>?`);
  } catch (e) {
    console.log(`beta answer failed: ${e && e.message}`);
    await privately('Something went wrong. Check whether they have the role, then try again.');
  }
  return undefined;
}

// A report sent from the app with a Discord name in it: note the time in that tester's record.
const plainName = (s) => stripControl(String(s || '')).replace(/[\u200B@]/g, '').replace(/#\d{1,4}$/, '').trim().toLowerCase();
async function betaCredit(env, contact) {
  const name = plainName(contact);
  if (!name || !env.DISCORD_BOT_TOKEN) return;
  try {
    for (const { msg, st } of await betaRecords(env)) {
      if (!st.accepted || st.ended || !st.names.some((n) => plainName(n) === name)) continue;
      const r = await botCall(env, 'PATCH', `/channels/${betaIds(env).apply}/messages/${msg.id}`,
        { embeds: [{ ...msg.embeds[0], footer: betaFooter({ ...st, report: nowS() }) }], allowed_mentions: { parse: [] } });
      if (!r.ok) console.log(`beta credit failed: HTTP ${r.status}`);
    }
  } catch (e) { console.log(`beta credit failed: ${e && e.message}`); }
}

// ---------- request handling ----------
async function handleReport(request, env, kind = 'report', ctx = undefined) {
  const client = request.headers.get('x-valtrainer-client') || '';
  if (!client.startsWith('ValTrainer/') || client.length > 64) return bad('missing or invalid client header');
  const type = (request.headers.get('content-type') || '').toLowerCase();
  if (!type.startsWith('application/json')) return bad('content-type must be application/json');
  if (Number(request.headers.get('content-length') || 0) > MAX_BODY) return tooLarge();
  const buf = await request.arrayBuffer();
  if (buf.byteLength > MAX_BODY) return tooLarge();

  const idea = kind === 'suggest';
  let report;
  try {
    const body = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(buf));
    report = idea ? validateIdea(body) : validate(body);
  } catch (e) {
    if (e instanceof BadRequest) return bad(e.message);
    if (e instanceof SyntaxError || e instanceof TypeError) return bad('invalid JSON');
    throw e;
  }

  // Bug reports -> #bug-reports (DISCORD_WEBHOOK_URL); suggestions -> #suggestions (DISCORD_SUGGEST_WEBHOOK_URL).
  const webhook = idea ? env.DISCORD_SUGGEST_WEBHOOK_URL : env.DISCORD_WEBHOOK_URL;
  if (!webhook) {
    console.log(`${idea ? 'DISCORD_SUGGEST_WEBHOOK_URL' : 'DISCORD_WEBHOOK_URL'} secret is not set`);
    return json(500, { ok: false, error: 'relay not configured' });
  }

  const perHour = Math.min(100, Math.max(1, parseInt(env.MAX_PER_HOUR, 10) || 5));
  // Separate hourly buckets for reports and suggestions (the daily total is shared).
  const ip = await hashIp((request.headers.get('cf-connecting-ip') || 'unknown') + (idea ? '|suggest' : ''));
  const wait = await limit(env.RATE, ip, perHour);
  if (wait) return json(429, { ok: false, error: 'rate limited', retry_after_s: wait }, { 'retry-after': String(wait) });

  const { payload, log } = idea ? { payload: buildIdeaPayload(report, env), log: '' } : buildPayload(report, env);
  const id = await postToDiscord(webhook, payload, log);
  if (id === null) return json(502, { ok: false, error: 'discord failed' });
  const credit = betaCredit(env, idea ? report.idea.contact : report.rep.contact);   // never fails the report
  if (ctx && ctx.waitUntil) ctx.waitUntil(credit); else await credit;
  return json(200, { ok: true, id });
}

export default {
  async fetch(request, env = {}, ctx = undefined) {
    const { pathname } = new URL(request.url);
    const m = request.method;
    if (m === 'OPTIONS' || (pathname === '/' && (m === 'GET' || m === 'HEAD'))) {
      return text(200, 'ValTrainer bug relay: OK. POST /report, POST /suggest, POST /interactions\n');
    }
    if (pathname === '/') return json(405, { ok: false, error: 'method not allowed' }, { allow: 'GET, OPTIONS' });
    if (!['/report', '/suggest', '/interactions'].includes(pathname)) return json(404, { ok: false, error: 'not found' });
    if (m !== 'POST') return json(405, { ok: false, error: 'method not allowed' }, { allow: 'POST, OPTIONS' });
    try {
      if (pathname === '/interactions') return await handleInteraction(request, env, ctx);
      return await handleReport(request, env, pathname === '/suggest' ? 'suggest' : 'report', ctx);
    } catch (e) {
      console.log(`unexpected error: ${e && e.message}`);
      return json(500, { ok: false, error: 'internal error' });
    }
  },
};

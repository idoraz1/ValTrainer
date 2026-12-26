// Weekly check of the beta testers (run by .github/workflows/discord-beta-activity.yml, zero dependencies).
//
// About one report a month keeps the role: after REMIND_DAYS without one the tester gets a friendly reminder, and
// GRACE_DAYS after that reminder the role ends (they can apply again at any time). A report is any of:
//   - a post in #bug-reports or #suggestions
//   - a report sent from the app with their Discord name in it (worker.js notes it in the record: "report <time>")
//   - a message in a feedback thread of #beta-testers (every beta gets one, see discord-beta-build.yml)
//
// The records are the accepted applications in the private applications channel, written by worker.js (/beta-tester): the
// embed's footer holds the state, "id 42 | accepted 1766700000 | report 1767000000". Someone who got the role by hand has
// no record and is never reminded or removed.
//
// The repository is public and so are its Actions logs: only counts are printed, never names or ids.
import { pathToFileURL } from 'node:url';

export const REMIND_DAYS = 30, GRACE_DAYS = 14;
const DAY = 86400;
const API = 'https://discord.com/api/v10';
const STATE_KEYS = ['id', 'applied', 'declined', 'accepted', 'report', 'reminded', 'ended'];

export function parseState(msg) {
  const out = {};
  for (const part of String(msg?.embeds?.[0]?.footer?.text || '').split(' | ')) {
    const m = /^([a-z]+) (\d+)$/.exec(part.trim());
    if (m && STATE_KEYS.includes(m[1])) out[m[1]] = m[1] === 'id' ? m[2] : Number(m[2]);
  }
  return out;
}
export const footerOf = (st) => ({ text: STATE_KEYS.filter((k) => st[k]).map((k) => `${k} ${st[k]}`).join(' | ') });

// When a Discord id (post, message) was created, in seconds.
export const snowflakeTime = (id) => Math.floor(Number((BigInt(id) >> 22n) + 1420070400000n) / 1000);

// What to do with one tester: 'keep', 'remind' or 'end'. last = their latest report (0 = none found).
export function decide(st, last, now) {
  const since = Math.max(st.accepted || 0, st.report || 0, last || 0);
  if (now - since < REMIND_DAYS * DAY) return 'keep';
  if (!st.reminded || st.reminded < since) return 'remind';   // a reminder before their last report doesn't count
  return now - st.reminded >= GRACE_DAYS * DAY ? 'end' : 'keep';
}

export function client(token, fetchFn = fetch, sleep = (ms) => new Promise((r) => setTimeout(r, ms))) {
  return async (method, path, body, reason) => {
    for (let attempt = 0; ; attempt++) {
      const r = await fetchFn(API + path, {
        method,
        headers: { authorization: `Bot ${token}`, 'content-type': 'application/json',
          'user-agent': 'DiscordBot (https://github.com/idoraz1/ValTrainer, 1)',
          ...(reason ? { 'x-audit-log-reason': encodeURIComponent(reason) } : {}) },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
      if (r.status === 429 && attempt < 5) {
        const wait = Number((await r.json().catch(() => ({}))).retry_after) || 1;
        await sleep(Math.min(30, wait + 0.25) * 1000);
        continue;
      }
      return { ok: r.ok, status: r.status, data: r.status === 204 ? null : await r.json().catch(() => null) };
    }
  };
}

// Reading must work or the whole check stops: a failed read must never look like "no reports".
async function read(api, path) {
  const r = await api('GET', path);
  if (!r.ok) throw new Error(`reading Discord failed (HTTP ${r.status}): nobody was reminded or removed`);
  return r.data;
}

async function messages(api, channel, since, maxPages = 20) {
  const all = [];
  for (let page = 0, before = ''; page < maxPages; page++) {
    const got = await read(api, `/channels/${channel}/messages?limit=100${before}`);
    all.push(...got);
    if (got.length < 100 || snowflakeTime(got[got.length - 1].id) < since) break;
    before = `&before=${got[got.length - 1].id}`;
  }
  return all;
}

async function threads(api, guild, channels, since) {
  const active = (await read(api, `/guilds/${guild}/threads/active`)).threads.filter((t) => channels.includes(t.parent_id));
  const all = [...active];
  for (const ch of channels) {
    for (let page = 0, before = ''; page < 20; page++) {
      const got = await read(api, `/channels/${ch}/threads/archived/public?limit=100${before}`);
      all.push(...got.threads);
      const oldest = got.threads[got.threads.length - 1]?.thread_metadata?.archive_timestamp;
      if (!got.has_more || !oldest || Date.parse(oldest) / 1000 < since) break;   // newest first
      before = `&before=${encodeURIComponent(oldest)}`;
    }
  }
  return all;
}

// Tester id -> time of their latest report since `since`.
export async function lastReports(api, cfg, ids, since) {
  const last = new Map();
  const note = (id, t) => { if (ids.has(id) && t >= since && t > (last.get(id) || 0)) last.set(id, t); };
  for (const t of await threads(api, cfg.guild, [...cfg.forums, cfg.channel], since)) {
    if (cfg.forums.includes(t.parent_id)) note(t.owner_id, snowflakeTime(t.id));
    else if (snowflakeTime(t.last_message_id || t.id) >= since) {
      for (const m of await messages(api, t.id, since)) note(m.author?.id, snowflakeTime(m.id));
    }
  }
  return last;
}

export async function run(api, cfg, { now = Math.floor(Date.now() / 1000), dry = false, log = console.log } = {}) {
  const records = (await messages(api, cfg.apply, 0)).map((msg) => ({ msg, st: parseState(msg) }))
    .filter((x) => x.st.id && x.st.accepted && !x.st.ended);
  const since = now - (REMIND_DAYS + GRACE_DAYS + 7) * DAY;
  const last = await lastReports(api, cfg, new Set(records.map((x) => x.st.id)), since);
  const sum = { testers: records.length, reported: 0, reminded: 0, ended: 0, gone: 0, failed: 0 };
  const lines = [];
  const update = async ({ msg, st }, change, content) => {
    const r = await api('PATCH', `/channels/${cfg.apply}/messages/${msg.id}`, { ...(content ? { content } : {}),
      embeds: [{ ...msg.embeds[0], footer: footerOf({ ...st, ...change }) }], allowed_mentions: { parse: [] } });
    if (!r.ok) sum.failed++;
  };
  const dm = async (id, content) => {
    const c = await api('POST', '/users/@me/channels', { recipient_id: id });
    return c.ok && (await api('POST', `/channels/${c.data.id}/messages`, { content })).ok;
  };
  for (const rec of records) {
    const { st } = rec, id = st.id, at = last.get(id) || 0;
    if (at) sum.reported++;
    const member = await api('GET', `/guilds/${cfg.guild}/members/${id}`);
    if (!member.ok && member.status !== 404) { sum.failed++; continue; }
    if (!member.ok || !member.data.roles.includes(cfg.role)) {   // left the server, or a moderator took the role away
      sum.gone++;
      if (!dry) await update(rec, { ended: now }, `\u23F9\uFE0F **Ended**: <@${id}> \u00B7 ${member.ok ? 'role removed by hand' : 'left the server'} \u00B7 <t:${now}:D>`);
      continue;
    }
    const what = decide(st, at, now);
    if (what === 'remind') {
      sum.reminded++;
      if (dry) continue;
      const text = `Hey! It's been about a month since your last ValTrainer report. To keep your **Beta Tester** role, send one before <t:${now + GRACE_DAYS * DAY}:D>.\n`
        + '"Tested it, all fine" counts too: write it in a feedback thread in #beta-testers, post in #bug-reports or #suggestions, or send a report from the app with your Discord name in it.';
      const told = await dm(id, text) || (await api('POST', `/channels/${cfg.channel}/messages`,
        { content: `<@${id}> ${text}`, allowed_mentions: { users: [id] } })).ok;
      if (!told) { sum.failed++; continue; }   // not told: don't start the 14 days
      await update(rec, { reminded: now });
      lines.push(`\u23F0 Reminded <@${id}>`);
    } else if (what === 'end') {
      sum.ended++;
      if (dry) continue;
      const r = await api('DELETE', `/guilds/${cfg.guild}/members/${id}/roles/${cfg.role}`, undefined, 'Beta tester: no report for over a month');
      if (!r.ok) { sum.failed++; continue; }
      await update(rec, { ended: now }, `\u23F9\uFE0F **Ended**: <@${id}> \u00B7 no report for over a month \u00B7 <t:${now}:D>`);
      await dm(id, 'Your ValTrainer **Beta Tester** role has ended because there was no report for over a month. Thanks for testing! You can come back any time with /beta-tester in the server.');
      lines.push(`\u23F9\uFE0F Role ended for <@${id}>`);
    }
  }
  if (lines.length) {
    const r = await api('POST', `/channels/${cfg.apply}/messages`,
      { content: `**Weekly beta tester check**\n${lines.join('\n')}`.slice(0, 2000), allowed_mentions: { parse: [] } });
    if (!r.ok) sum.failed++;
  }
  log(`${dry ? 'Dry run, nothing changed. ' : ''}Testers: ${sum.testers}, with a recent post or comment: ${sum.reported}, `
    + `reminded: ${sum.reminded}, role ended: ${sum.ended}, already gone: ${sum.gone}, failed: ${sum.failed}`);
  return sum;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const e = process.env;
  const cfg = { guild: e.GUILD_ID, role: e.BETA_ROLE_ID, channel: e.BETA_CHANNEL_ID, apply: e.BETA_APPLY_CHANNEL_ID,
    forums: String(e.FORUM_IDS || '').split(',').map((x) => x.trim()).filter(Boolean) };
  const missing = Object.entries(cfg).filter(([, v]) => !v || !v.length).map(([k]) => k);
  if (!e.DISCORD_BOT_TOKEN || missing.length) {
    console.error(`::error::Not set: ${[...(e.DISCORD_BOT_TOKEN ? [] : ['DISCORD_BOT_TOKEN']), ...missing].join(', ')}`);
    process.exit(1);
  }
  try {
    const sum = await run(client(e.DISCORD_BOT_TOKEN), cfg, { dry: e.DRY_RUN === 'true' });
    process.exit(sum.failed ? 1 : 0);
  } catch (err) { console.error(`::error::${err.message}`); process.exit(1); }
}

using System.Text;
using ValTrainer.Core;

namespace ValTrainer.Warmup;

/// <summary>
/// Playlist share codes: "VT-" + Crockford base32 of a small binary, e.g. "VT-0AJ6CWV1E8G…".
/// <code>
/// byte    version (1)
/// byte    name length n (UTF-8 bytes, 1..96), then n bytes of name (1..24 characters)
/// byte    step count (2..15)
/// steps   per step: byte = index into <see cref="Table"/>; a deathmatch step adds one byte = length / 30 s
/// byte    CRC-8 (polynomial 0x07) of everything above
/// </code>
/// Base32 uses Crockford's alphabet (0-9, A-Z without I, L, O, U), so a code survives any letter case, and reading
/// I/L as 1 and O as 0 forgives the usual typos; spaces and dashes inside are ignored. Eight drills with a 12-letter
/// name are about 45 characters.
/// <para>Decoding never runs anything. A newer version byte or a drill index this build doesn't know gives the "made by
/// a newer ValTrainer" message; a bad checksum or broken structure gives "damaged".</para>
/// <para>Dev: <c>--playlist-test</c> runs <see cref="SelfTest"/> (works with --headless).</para>
/// </summary>
public static class PlaylistCode
{
    public const string Prefix = "VT-";
    public const byte Version = 1;
    const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    const int MaxNameBytes = Playlists.MaxName * 4;

    /// <summary>
    /// FROZEN drill table: a code stores each drill as its index here. APPEND-ONLY: never reorder, remove or rename an
    /// entry, or every code shared so far would decode to the wrong drills. A drill that is retired stays in the table
    /// (decoding then reports it as unknown); a renamed key gets a new entry at the end. At most 256 entries (one byte).
    /// </summary>
    public static readonly string[] Table =
    {
        // 0–30: the menu drills (v1.27)
        "gridshot", "flick", "spider", "tracking", "strafebots", "peek", "operator", "sheriff", "spray_vandal", "spray_phantom",
        "spray_transfer", "counterstrafe", "peekduel", "strafeduel", "siteclear", "flashmap", "reaction", "deathmatch", "microshot",
        "microshot_dense", "switch", "popup", "longtaps", "jumppeek", "jigglepeek", "strafejump", "peek_mix", "postplant", "retake",
        "anchor", "sound",
        // 31–66: per-agent drills (v1.27)
        "flashpeek:phoenix", "flashpeek:skye", "flashpeek:yoru", "flashpeek:kayo", "flashpeek:breach", "flashpeek:gekko",
        "flashpeek:reyna", "flashpeek:omen", "flashpeek:hush",
        "recon:sova", "recon:fade",
        "smokeexec:brimstone", "smokeexec:omen", "smokeexec:astra", "smokeexec:clove", "smokeexec:viper", "smokeexec:harbor", "smokeexec:miks",
        "mobility:jett", "mobility:neon", "mobility:raze", "mobility:reyna", "mobility:yoru", "mobility:waylay", "mobility:iso", "mobility:hush",
        "chamber:headhunter", "chamber:tdf",
        "anchor:killjoy", "anchor:cypher", "anchor:deadlock", "anchor:vyse", "anchor:sage", "anchor:veto", "anchor:chamber",
        "postplant:viper",
        // append new drills below this line, never above
        "clutch1v3", // 67 (v1.28)
        "crouchpeek", // 68 (v1.29)
    };

    static int IndexOf(string key) => Array.FindIndex(Table, t => t.Equals(key, StringComparison.OrdinalIgnoreCase));

    // ---------------- encode ----------------

    /// <summary>The share code of a valid playlist (see <see cref="Playlists.Problem"/>); throws on drills outside the table.</summary>
    public static string Encode(Playlist p)
    {
        var name = Encoding.UTF8.GetBytes(p.Example ? L.T(p.Name) : p.Name.Trim());
        if (name.Length == 0 || name.Length > MaxNameBytes) throw new ArgumentException("bad name length");
        if (p.Steps.Count < Playlists.MinSteps || p.Steps.Count > Playlists.MaxSteps) throw new ArgumentException("bad step count");
        var b = new List<byte> { Version, (byte)name.Length };
        b.AddRange(name);
        b.Add((byte)p.Steps.Count);
        foreach (var s in p.Steps)
        {
            int i = IndexOf(s.Mode);
            if (i < 0) throw new ArgumentException($"drill '{s.Mode}' is not in the code table");
            b.Add((byte)i);
            if (Playlists.IsDm(s.Mode)) b.Add((byte)Math.Clamp((s.Seconds > 0 ? s.Seconds : Playlists.DefaultDm) / 30, 1, 255));
        }
        b.Add(Crc8(b));
        return Prefix + ToBase32(b.ToArray());
    }

    // ---------------- decode ----------------

    /// <summary>Reads a pasted code. On failure <paramref name="error"/> is a message in the UI language.</summary>
    public static bool TryDecode(string? code, out Playlist? playlist, out string error)
    {
        playlist = null;
        error = "";
        string s = (code ?? "").Trim();
        if (s.Length == 0) { error = L.T("Paste a playlist code first"); return false; }
        if (!s.StartsWith("VT", StringComparison.OrdinalIgnoreCase)) { error = L.T("That isn't a playlist code: they start with VT-"); return false; }
        s = s[2..];
        var bytes = FromBase32(s, out char bad, out bool padBad);
        if (bytes == null) { error = L.F($"That isn't a playlist code: \"{L.Raw(bad.ToString())}\" can't be in one"); return false; }
        string damaged = L.T("This code is damaged or incomplete. Copy it again");
        if (bytes.Length < 4 || padBad) { error = damaged; return false; }
        // The version is checked before the checksum: a newer format may have a different layout (even checksum).
        if (bytes[0] > Version) { error = L.T("This code was made by a newer ValTrainer. Update to import it"); return false; }
        if (bytes[0] == 0) { error = damaged; return false; }
        // The layout must end exactly at the last byte, so a changed name length or step count can't move the checksum;
        // with it in place, CRC-8 catches every change of up to 8 bits in a row, i.e. any one mistyped character.
        int end = Length(bytes);
        if (end < 0 || end != bytes.Length - 1 || bytes[end] != Crc8(bytes.AsSpan(0, end).ToArray())) { error = damaged; return false; }
        int at = 1;
        int n = bytes[at++];
        string name;
        try { name = new UTF8Encoding(false, true).GetString(bytes, at, n); }
        catch (ArgumentException) { error = damaged; return false; }
        at += n;
        name = Clean(name);
        int count = bytes[at++];
        var p = new Playlist { Id = Playlists.NewId(), Name = name, Created = DateTime.Now };
        for (int i = 0; i < count; i++)
        {
            int idx = bytes[at++];
            if (idx >= Table.Length) { error = L.T("This code was made by a newer ValTrainer. Update to import it"); return false; }
            string mode = Table[idx];
            int secs = 0;
            if (Playlists.IsDm(mode)) secs = Snap(bytes[at++] * 30);
            if (!Agents.AgentDrills.Exists(mode)) { error = L.T("This code was made by a newer ValTrainer. Update to import it"); return false; }
            p.Steps.Add(new PlaylistStep { Mode = mode, Seconds = secs });
        }
        if (name.Length == 0 || name.Length > Playlists.MaxName || count < Playlists.MinSteps || count > Playlists.MaxSteps) { error = damaged; return false; }
        playlist = p;
        return true;
    }

    /// <summary>Index of the checksum byte (the length of the payload), or -1 when the structure doesn't fit.</summary>
    static int Length(byte[] b)
    {
        int at = 1;
        if (at >= b.Length) return -1;
        int n = b[at++];
        if (n == 0 || n > MaxNameBytes) return -1;
        at += n;
        if (at >= b.Length) return -1;
        int count = b[at++];
        if (count < Playlists.MinSteps || count > Playlists.MaxSteps) return -1;
        for (int i = 0; i < count; i++)
        {
            if (at >= b.Length) return -1;
            int idx = b[at++];
            if (idx < Table.Length && Playlists.IsDm(Table[idx])) at++;
        }
        return at < b.Length ? at : -1;
    }

    static int Snap(int secs) => Playlists.DmLengths.OrderBy(v => Math.Abs(v - secs)).First();

    /// <summary>Control characters out, whitespace collapsed, at most <see cref="Playlists.MaxName"/> characters.</summary>
    public static string Clean(string name)
    {
        var sb = new StringBuilder();
        foreach (char c in name) sb.Append(char.IsControl(c) ? ' ' : c);
        string s = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return s.Length > Playlists.MaxName ? s[..Playlists.MaxName].TrimEnd() : s;
    }

    // ---------------- base32 + CRC ----------------

    static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buf = 0, bits = 0;
        foreach (byte x in data)
        {
            buf = (buf << 8) | x;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buf >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Alphabet[(buf << (5 - bits)) & 31]);
        return sb.ToString();
    }

    /// <summary>Crockford base32 → bytes (case-insensitive; I/L = 1, O = 0; spaces and dashes skipped). Null with the
    /// offending character when the text holds anything else; <paramref name="padBad"/> when the unused bits of the last
    /// character aren't 0 (the encoder always leaves them 0).</summary>
    static byte[]? FromBase32(string s, out char bad, out bool padBad)
    {
        bad = ' ';
        padBad = false;
        var outp = new List<byte>(s.Length * 5 / 8 + 1);
        int buf = 0, bits = 0;
        foreach (char ch in s)
        {
            if (ch is '-' or ' ' or '\t' or '\r' or '\n') continue;
            char c = char.ToUpperInvariant(ch);
            c = c switch { 'I' or 'L' => '1', 'O' => '0', _ => c };
            int v = Alphabet.IndexOf(c);
            if (v < 0) { bad = ch; return null; }
            buf = ((buf << 5) | v) & 0xFFFF;
            bits += 5;
            if (bits >= 8)
            {
                outp.Add((byte)(buf >> (bits - 8)));
                bits -= 8;
            }
        }
        padBad = bits > 0 && (buf & ((1 << bits) - 1)) != 0;
        return outp.ToArray();
    }

    static byte Crc8(IEnumerable<byte> data)
    {
        byte crc = 0;
        foreach (byte x in data)
        {
            crc ^= x;
            for (int i = 0; i < 8; i++) crc = (byte)((crc & 0x80) != 0 ? (crc << 1) ^ 0x07 : crc << 1);
        }
        return crc;
    }

    // ---------------- self-test ----------------

    static int pass, fail;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) pass++;
        else fail++;
        Log.Info($"[playlist-test] {(ok ? "PASS" : "FAIL")} {what}{(ok || detail.Length == 0 ? "" : ": " + detail)}");
    }

    static bool Same(Playlist a, Playlist b) =>
        a.Name == b.Name && a.Steps.Count == b.Steps.Count &&
        a.Steps.Zip(b.Steps).All(t => t.First.Mode == t.Second.Mode && (Playlists.IsDm(t.First.Mode) ? t.First.Seconds == t.Second.Seconds : true));

    /// <summary>Dev "--playlist-test": round trips, damaged and newer codes, typos and case, code length. Returns failures.</summary>
    public static int SelfTest()
    {
        pass = fail = 0;
        try
        {
            // the table: unique keys, every entry startable in this build, fits a byte
            Check("table keys are unique", Table.Distinct(StringComparer.OrdinalIgnoreCase).Count() == Table.Length);
            Check("table fits one byte", Table.Length <= 256);
            var missing = Table.Where(k => !Agents.AgentDrills.Exists(k)).ToList();
            Check("every table drill exists", missing.Count == 0, string.Join(", ", missing));

            var p = new Playlist
            {
                Name = "Morning aim",
                Steps = new() { S("tracking"), S("flick"), S("strafebots"), S("spray_vandal"), S("peekduel"), S("postplant:viper"), S("counterstrafe"), S("deathmatch", 180) },
            };
            string code = Encode(p);
            Check("8-step code is shorter than 60 characters", code.Length < 60, $"{code.Length}: {code}");
            Check("code starts with VT-", code.StartsWith(Prefix));
            Check("round trip", TryDecode(code, out var back, out var err) && Same(p, back!), err);
            Check("lower case decodes", TryDecode(code.ToLowerInvariant(), out back, out err) && Same(p, back!), err);
            Check("O/0 and I/1 typos decode", TryDecode(Prefix + code[3..].Replace('0', 'O').Replace('1', 'I'), out back, out err) && Same(p, back!), err);
            Check("spaces and dashes are ignored", TryDecode(" " + code[..10] + " - " + code[10..] + "\n", out back, out err) && Same(p, back!), err);

            // every drill and every deathmatch length round-trips
            foreach (var chunk in Table.Select((k, i) => (k, i)).GroupBy(x => x.i / Playlists.MaxSteps))
            {
                var all = new Playlist { Name = "All", Steps = chunk.Select(x => S(x.k, Playlists.IsDm(x.k) ? 300 : 0)).ToList() };
                if (all.Steps.Count < Playlists.MinSteps) all.Steps.Add(S("flick"));
                Check($"round trip drills {chunk.First().i}–{chunk.Last().i}", TryDecode(Encode(all), out back, out err) && Same(all, back!), err);
            }
            foreach (int len in Playlists.DmLengths)
            {
                var dm = new Playlist { Name = "DM", Steps = new() { S("flick"), S("deathmatch", len) } };
                Check($"deathmatch {len} s", TryDecode(Encode(dm), out back, out err) && back!.Steps[1].Seconds == len, err);
            }
            var uni = new Playlist { Name = "Ünïcødé ⚡ aim 日本", Steps = new() { S("gridshot"), S("deathmatch", 60) } };
            Check("unicode name", TryDecode(Encode(uni), out back, out err) && Same(uni, back!), err);
            var longName = new Playlist { Name = new string('W', Playlists.MaxName), Steps = Enumerable.Repeat(S("flick"), Playlists.MaxSteps).ToList() };
            Check("24-character name, 15 drills", TryDecode(Encode(longName), out back, out err) && Same(longName, back!), err);

            // damage: every single-character change is caught (CRC-8 catches every single-symbol error)
            int caught = 0, tried = 0;
            for (int i = Prefix.Length; i < code.Length; i++)
                foreach (char c in Alphabet)
                {
                    if (c == code[i]) continue;
                    tried++;
                    string bent = code[..i] + c + code[(i + 1)..];
                    if (!TryDecode(bent, out var b2, out _) || !Same(p, b2!)) caught++;
                }
            Check("every one-character change is rejected", caught == tried, $"{tried - caught} of {tried} accepted");
            Check("bad checksum rejected", !TryDecode(code[..^2] + (code[^2] == 'A' ? 'B' : 'A') + code[^1], out _, out err) && err.Length > 0);
            Check("truncated code rejected", !TryDecode(code[..^6], out _, out err) && err.Length > 0);
            Check("empty code rejected", !TryDecode("  ", out _, out err) && err.Length > 0);
            Check("missing prefix rejected", !TryDecode(code[3..], out _, out err) && err.Length > 0);
            Check("bad character rejected", !TryDecode(code[..8] + "U" + code[9..], out _, out err) && err.Contains('U'), err);

            // newer codes: version 2, a drill index past the table
            var raw = new List<byte> { 2, 1, (byte)'x', 2, 1, 1 };
            raw.Add(Crc8(raw));
            Check("newer version → update message", !TryDecode(Prefix + ToBase32(raw.ToArray()), out _, out err) && err.Contains("newer"), err);
            raw = new List<byte> { 1, 1, (byte)'x', 2, 1, 250 };
            raw.Add(Crc8(raw));
            Check("unknown drill → update message", !TryDecode(Prefix + ToBase32(raw.ToArray()), out _, out err) && err.Contains("newer"), err);
            raw = new List<byte> { 1, 1, (byte)'x', 1, 1 };
            raw.Add(Crc8(raw));
            Check("one-step code rejected", !TryDecode(Prefix + ToBase32(raw.ToArray()), out _, out err) && err.Length > 0);

            // the examples are valid and shareable
            foreach (var ex in Playlists.Examples)
                Check($"example {ex.Id} is valid and round-trips", Playlists.Problem(ex) == null && TryDecode(Encode(ex), out back, out err) && back!.Steps.Count == ex.Steps.Count, err);
            Log.Info($"[playlist-test] sample code: {code}");
        }
        catch (Exception e) { Check("unexpected exception", false, e.ToString()); }
        Log.Info($"[playlist-test] RESULT: {(fail == 0 ? "PASS" : "FAIL")} ({pass} passed, {fail} failed)");
        return fail;
    }

    static PlaylistStep S(string mode, int secs = 0) => new() { Mode = mode, Seconds = Playlists.IsDm(mode) ? (secs > 0 ? secs : Playlists.DefaultDm) : 0 };
}

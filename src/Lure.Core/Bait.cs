using System.Runtime.InteropServices;
using System.Text;

namespace Lure;

/// <summary>What a thief would hope to find in a file.</summary>
public enum After { Nothing, Passwords, Sessions, Cards, Wallets, DeveloperKeys, ServerLogins }

/// <param name="Name">Path inside its folder.</param>
/// <param name="Hoped">Nothing means a plain file: a thief has no use for it, but a backup or a zip tool reads it like any other.</param>
public sealed record Bait(string Name, After Hoped, Func<byte[]> Make) { public bool Secret => Hoped != After.Nothing; }

/// <param name="Folder">Path inside the home folder. LURE makes this folder itself and never uses one that is already there.</param>
/// <param name="Needs">Only placed when this folder exists already: the fake one goes beside the real one.</param>
/// <param name="Unless">Not placed when one of these exists: a real program lives here, or a real tool would read the fake file.</param>
/// <param name="Title">How to call it in a sentence.</param>
public sealed record BaitFolder(string Folder, string Title, string? Needs, string[] Unless, Bait[] Files)
{
    /// <summary>A folder with nothing of value in it. Whoever reads this too is going through everything.</summary>
    public bool Ordinary => Files.All(f => !f.Secret);
}

/// <summary>
/// The fake files. They have the right names, places and shapes, so a program takes them for real. Everything inside
/// is made here and says what it is: no value has the format of a real key, and every address ends in ".invalid", which can never exist.
/// </summary>
public static class Baits
{
    const string Local = @"AppData\Local\", Roaming = @"AppData\Roaming\";
    const string Note = "This is a decoy made by LURE. It is not a password, a key or a wallet, and it opens nothing.";

    static Bait[] Chromium(string dir = "") =>
    [
        new(dir + "Affiliation Database", After.Nothing, () => Table("CREATE TABLE eq_classes(id INTEGER PRIMARY KEY)", "", 0)),
        new(dir + "Favicons", After.Nothing, () => Table("CREATE TABLE icon_mapping(id INTEGER PRIMARY KEY, page_url TEXT, icon_id INTEGER)", "INSERT INTO icon_mapping(page_url,icon_id) VALUES('https://site{0}.invalid/',{0})", 40)),
        new(dir + "Login Data", After.Passwords, () => Table("CREATE TABLE logins(origin_url TEXT, action_url TEXT, username_element TEXT, username_value TEXT, password_element TEXT, password_value BLOB, signon_realm TEXT, date_created INTEGER, blacklisted_by_user INTEGER, scheme INTEGER, times_used INTEGER)",
            "INSERT INTO logins VALUES('https://site{0}.invalid/login','','user','decoy{0}@nobody.invalid','pass',CAST('" + Note + "' AS BLOB),'https://site{0}.invalid/',13300000000000000+{0},0,0,{0})", 60)),
        new(dir + @"Network\Cookies", After.Sessions, () => Table("CREATE TABLE cookies(creation_utc INTEGER, host_key TEXT, name TEXT, value TEXT, encrypted_value BLOB, path TEXT, expires_utc INTEGER, is_secure INTEGER, is_httponly INTEGER)",
            "INSERT INTO cookies VALUES(13300000000000000+{0},'.site{0}.invalid','session','',CAST('" + Note + "' AS BLOB),'/',13400000000000000,1,1)", 900)),
        new(dir + "Top Sites", After.Nothing, () => Table("CREATE TABLE top_sites(url TEXT PRIMARY KEY, url_rank INTEGER, title TEXT)", "INSERT INTO top_sites VALUES('https://site{0}.invalid/',{0},'Site {0}')", 12)),
        new(dir + "Web Data", After.Cards, () => Table("CREATE TABLE credit_cards(guid TEXT, name_on_card TEXT, expiration_month INTEGER, expiration_year INTEGER, card_number_encrypted BLOB)",
            "INSERT INTO credit_cards VALUES('decoy-{0}','NOBODY AT ALL',1,2000,CAST('" + Note + "' AS BLOB))", 3)),
    ];

    static Bait[] WholeBrowser() => [new("Local State", After.Passwords, () => Text("{\"os_crypt\":{\"encrypted_key\":\"" + Base64(Note) + "\"},\"profile\":{\"last_used\":\"Default\"}}")), .. Chromium(@"Default\")];
    static BaitFolder Plain(string folder, params string[] names) => new(folder, "an ordinary folder", null, [], [.. names.Select(n => new Bait(n, After.Nothing, () => Text($"{n}\r\nLast changed in spring.\r\n" + string.Concat(Enumerable.Range(1, 30).Select(i => $"{i}. soft, warm, medium {i * 7 % 11}\r\n")))))]);

    public static readonly BaitFolder[] All =
    [
        // Ordinary folders, named to come early in a list. A backup, a search or a zip of the whole home folder reads them before it meets a secret.
        Plain(".archive-notes", "index.txt", "list.txt", "older.txt"),
        Plain(Local + "Audio Presets", "evening.txt", "morning.txt", "speech.txt"),
        Plain(Roaming + "Accent Colors", "autumn.txt", "sand.txt", "sea.txt"),
        // And two at the far end, because some programs walk from the last folder to the first. The zip tool of Windows does.
        Plain(Local + "Window Layouts", "desk.txt", "sofa.txt", "travel.txt"),
        Plain(Roaming + "Window Themes", "linen.txt", "oak.txt", "wool.txt"),

        // Beside something real.
        new(Local + @"Google\Chrome\User Data\Backup Default", "a second Chrome profile", Local + @"Google\Chrome\User Data", [], Chromium()),
        new(Local + @"Google\Chrome\User Data\Profile 8", "an old Chrome profile", Local + @"Google\Chrome\User Data", [], Chromium()),
        new(Local + @"Microsoft\Edge\User Data\Backup Default", "a second Edge profile", Local + @"Microsoft\Edge\User Data", [], Chromium()),
        new(Roaming + @"Mozilla\Firefox\Profiles\0c4kq1vz.default-backup", "a second Firefox profile", Roaming + @"Mozilla\Firefox\Profiles", [],
        [
            new("containers.json", After.Nothing, () => Text("{\"version\":5,\"identities\":[]}")),
            new("cookies.sqlite", After.Sessions, () => Table("CREATE TABLE moz_cookies(id INTEGER PRIMARY KEY, name TEXT, value TEXT, host TEXT, path TEXT, expiry INTEGER)", "INSERT INTO moz_cookies(name,value,host,path,expiry) VALUES('session','" + Note + "','.site{0}.invalid','/',1900000000)", 700)),
            new("key4.db", After.Passwords, () => Table("CREATE TABLE metaData(id TEXT PRIMARY KEY, item1 BLOB, item2 BLOB)", "INSERT INTO metaData VALUES('decoy-{0}',CAST('" + Note + "' AS BLOB),NULL)", 1)),
            new("logins.json", After.Passwords, () => Text("{\"nextId\":31,\"logins\":[" + string.Join(",", Enumerable.Range(1, 30).Select(i => $"{{\"id\":{i},\"hostname\":\"https://site{i}.invalid\",\"encryptedUsername\":\"{Base64("decoy " + i)}\",\"encryptedPassword\":\"{Base64(Note)}\"}}")) + "]}")),
            new("times.json", After.Nothing, () => Text("{\"created\":1690000000000,\"firstUse\":null}")),
        ]),
        new(@".ssh\backup", "old SSH keys", ".ssh", [],
        [
            new("config", After.Nothing, () => Text("Host old-server\n  HostName server.invalid\n  User nobody\n")),
            new("id_ed25519", After.DeveloperKeys, () => Key(1)),
            new("id_rsa", After.DeveloperKeys, () => Key(9)),
        ]),

        // Programs the user does not have, at the exact place a thief looks for them.
        new(Local + @"BraveSoftware\Brave-Browser\User Data", "passwords in the Brave browser", null, [Local + "BraveSoftware", @"%ProgramFiles%\BraveSoftware"], WholeBrowser()),
        new(Roaming + @"Electrum\wallets", "an Electrum wallet", null, [Roaming + "Electrum"],
        [
            new("default_wallet", After.Wallets, () => Text("{\"seed_version\":18,\"wallet_type\":\"standard\",\"use_encryption\":false,\"keystore\":{\"type\":\"bip32\",\"seed\":\"" + Note + "\"}}")),
            new("wallet_2021", After.Wallets, () => Text("{\"seed_version\":17,\"wallet_type\":\"standard\",\"use_encryption\":false,\"keystore\":{\"type\":\"bip32\",\"seed\":\"" + Note + "\"}}")),
        ]),
        new(Roaming + "FileZilla", "saved server logins in FileZilla", null, [Roaming + "FileZilla", @"%ProgramFiles%\FileZilla FTP Client"],
        [
            new("layout.xml", After.Nothing, () => Text("<?xml version=\"1.0\"?>\n<FileZilla3><Layout/></FileZilla3>")),
            new("recentservers.xml", After.ServerLogins, Servers), new("sitemanager.xml", After.ServerLogins, Servers),
        ]),
        new(".aws", "Amazon cloud keys", null, [".aws", @"%ProgramFiles%\Amazon\AWSCLIV2"],
        [
            new("config", After.Nothing, () => Text("[default]\nregion = nowhere\noutput = json\n")),
            new("credentials", After.DeveloperKeys, () => Text("[default]\naws_access_key_id = LURE-DECOY-NOT-A-KEY\naws_secret_access_key = " + Note.Replace(' ', '-') + "\n")),
        ]),
    ];

    static byte[] Text(string s) => Encoding.UTF8.GetBytes(s);
    static string Base64(string s) => Convert.ToBase64String(Text(s));
    /// <summary>The frame of a key file around plain sentences. Decoded, it reads "This is a decoy made by LURE".</summary>
    static byte[] Key(int repeat) => Text("-----BEGIN OPENSSH PRIVATE KEY-----\n" + string.Join("\n", Base64(string.Concat(Enumerable.Repeat(Note + " ", repeat * 3))).Chunk(70).Select(c => new string(c))) + "\n-----END OPENSSH PRIVATE KEY-----\n");
    static byte[] Servers() => Text("<?xml version=\"1.0\"?>\n<FileZilla3><Servers>" + string.Concat(Enumerable.Range(1, 6).Select(i => $"<Server><Host>server{i}.invalid</Host><Port>21</Port><User>nobody</User><Pass encoding=\"base64\">{Base64(Note)}</Pass></Server>")) + "</Servers></FileZilla3>");

    // A real, tiny database, made with the SQLite that is part of Windows.
    [DllImport("winsqlite3", CharSet = CharSet.Unicode)] static extern int sqlite3_open16(string path, out nint db);
    [DllImport("winsqlite3")] static extern int sqlite3_exec(nint db, byte[] sql, nint cb, nint arg, nint err);
    [DllImport("winsqlite3")] static extern int sqlite3_close(nint db);
    static byte[] Table(string create, string insert, int rows)
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"lure-{Guid.NewGuid():N}.tmp");
        try
        {
            if (sqlite3_open16(tmp, out nint db) != 0) throw new IOException("Could not make a fake database.");
            var sql = new StringBuilder("PRAGMA encoding='UTF-8'; PRAGMA page_size=4096; PRAGMA journal_mode=OFF; PRAGMA synchronous=OFF; BEGIN; ").Append(create).Append(';');
            for (int i = 1; i <= rows; i++) sql.AppendFormat(insert, i).Append(';');
            int rc = sqlite3_exec(db, [.. Text(sql.Append("COMMIT;").ToString()), 0], 0, 0, 0);
            sqlite3_close(db);
            return rc == 0 ? File.ReadAllBytes(tmp) : throw new IOException($"Could not fill a fake database ({rc}).");
        }
        finally { File.Delete(tmp); }
    }
}

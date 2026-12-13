using Microsoft.Data.Sqlite;
using Swordcraft;
using System.Text.Json;

namespace Swordcraft.Server;

public sealed record Deck(string Name, string[] Cards);

public sealed class RequestError(int status, string message) : Exception(message)
{
    public int Status => status;
}

public sealed class GameDatabase
{
    private readonly string connectionString;

    public GameDatabase(string filename, CardDefinition[] cards)
    {
        DeckValidator.ReadCatalog(cards);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = filename,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 3
        }.ToString();

        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var version = Query(db, transaction, "PRAGMA user_version");
        if ((long)version.ExecuteScalar()! > 1)
            throw new InvalidDataException("현재 서버보다 높은 버전의 데이터베이스입니다.");

        using var schema = Query(db, transaction, """
            PRAGMA user_version = 1;
            CREATE TABLE IF NOT EXISTS profiles (
                id TEXT PRIMARY KEY, credential TEXT NOT NULL UNIQUE
            ) STRICT;
            CREATE TABLE IF NOT EXISTS catalog (
                code TEXT PRIMARY KEY, definition TEXT NOT NULL
            ) STRICT;
            CREATE TABLE IF NOT EXISTS saved_decks (
                owner TEXT NOT NULL REFERENCES profiles(id), name TEXT NOT NULL,
                PRIMARY KEY(owner, name)
            ) STRICT;
            CREATE TABLE IF NOT EXISTS saved_cards (
                owner TEXT NOT NULL, deck TEXT NOT NULL,
                slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 10),
                code TEXT NOT NULL REFERENCES catalog(code) CHECK(code <> 'OchsAttack'),
                PRIMARY KEY(owner, deck, slot),
                FOREIGN KEY(owner, deck) REFERENCES saved_decks(owner, name)
                    ON DELETE CASCADE ON UPDATE CASCADE
            ) STRICT;
            CREATE TABLE IF NOT EXISTS results (
                id TEXT PRIMARY KEY, first TEXT NOT NULL REFERENCES profiles(id),
                second TEXT NOT NULL REFERENCES profiles(id), winner INTEGER NOT NULL CHECK(winner BETWEEN 0 AND 2),
                reason TEXT NOT NULL, completed TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            ) STRICT;
            """);
        schema.ExecuteNonQuery();
        foreach (var card in cards)
        {
            using var save = Query(db, transaction, """
                INSERT INTO catalog(code,definition) VALUES ($0,$1)
                ON CONFLICT(code) DO UPDATE SET definition=excluded.definition
                """, card.code, JsonSerializer.Serialize(card, Wire.Json));
            save.ExecuteNonQuery();
        }
        using var purge = Query(db, transaction,
            "DELETE FROM catalog WHERE code NOT IN (SELECT value FROM json_each($0))",
            JsonSerializer.Serialize(cards.Select(card => card.code)));
        purge.ExecuteNonQuery();
        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }

    private static SqliteCommand Query(SqliteConnection db, SqliteTransaction? transaction,
        string sql, params object[] values)
    {
        var query = db.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = sql;
        for (int i = 0; i < values.Length; ++i)
            query.Parameters.AddWithValue("$" + i, values[i]);
        return query;
    }

    public string Profile(string credential)
    {
        using var db = Open();
        using var read = Query(db, null, "SELECT id FROM profiles WHERE credential=$0", credential);
        if (read.ExecuteScalar() is string existing) return existing;

        using var create = Query(db, null,
            "INSERT INTO profiles VALUES ($0,$1) ON CONFLICT(credential) DO NOTHING",
            Guid.NewGuid().ToString("N"), credential);
        create.ExecuteNonQuery();
        return (string)read.ExecuteScalar()!;
    }

    public List<Deck> List(string owner)
    {
        using var db = Open();
        using var query = Query(db, null,
            "SELECT deck,code FROM saved_cards WHERE owner=$0 ORDER BY deck,slot", owner);
        return ReadDecks(query);
    }

    private static List<Deck> ReadDecks(SqliteCommand query)
    {
        using var rows = query.ExecuteReader();
        Dictionary<string, List<string>> byName = new();
        while (rows.Read())
        {
            string name = rows.GetString(0);
            if (!byName.TryGetValue(name, out var cards))
                byName.Add(name, cards = []);
            cards.Add(rows.GetString(1));
        }
        return byName.Select(pair => new Deck(pair.Key, pair.Value.ToArray())).ToList();
    }

    public Deck Get(string owner, string name)
    {
        using var db = Open();
        return Get(db, null, owner, name);
    }

    private static Deck Get(SqliteConnection db, SqliteTransaction? transaction, string owner, string name)
    {
        using var query = Query(db, transaction,
            "SELECT deck,code FROM saved_cards WHERE owner=$0 AND deck=$1 ORDER BY slot", owner, name);
        return ReadDecks(query).SingleOrDefault() ?? throw Missing();
    }

    private static RequestError Missing() => new(404, "덱을 찾을 수 없습니다.");
    private static RequestError Conflict() => new(409, "같은 이름의 덱이 있습니다.");

    public bool Save(string owner, Deck deck, bool createOnly)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        bool created = Save(db, transaction, owner, deck, createOnly);
        transaction.Commit();
        return created;
    }

    private static bool Save(SqliteConnection db, SqliteTransaction transaction,
        string owner, Deck deck, bool createOnly)
    {
        if (!DeckValidator.IsValid(deck.Cards)) throw new RequestError(400, "덱 구성을 확인하세요.");
        using var add = Query(db, transaction,
            "INSERT INTO saved_decks VALUES ($0,$1) ON CONFLICT(owner,name) DO NOTHING", owner, deck.Name);
        bool created = add.ExecuteNonQuery() == 1;
        if (!created && createOnly) throw Conflict();
        if (!created)
        {
            using var clear = Query(db, transaction,
                "DELETE FROM saved_cards WHERE owner=$0 AND deck=$1", owner, deck.Name);
            clear.ExecuteNonQuery();
        }

        for (int i = 0; i < deck.Cards.Length; ++i)
        {
            using var insert = Query(db, transaction,
                "INSERT INTO saved_cards VALUES ($0,$1,$2,$3)", owner, deck.Name, i, deck.Cards[i]);
            insert.ExecuteNonQuery();
        }
        return created;
    }

    public Deck Rename(string owner, string name, string replacement)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Deck deck = Get(db, transaction, owner, name);
        using var update = Query(db, transaction,
            "UPDATE OR IGNORE saved_decks SET name=$0 WHERE owner=$1 AND name=$2", replacement, owner, name);
        if (update.ExecuteNonQuery() == 0) throw Conflict();
        transaction.Commit();
        return deck with { Name = replacement };
    }

    public void Delete(string owner, string name)
    {
        using var db = Open();
        using var delete = Query(db, null,
            "DELETE FROM saved_decks WHERE owner=$0 AND name=$1", owner, name);
        if (delete.ExecuteNonQuery() == 0) throw Missing();
    }

    public void Record(string id, string first, string second, int winner, string reason)
    {
        using var db = Open();
        using var insert = Query(db, null,
            "INSERT INTO results(id,first,second,winner,reason) VALUES ($0,$1,$2,$3,$4)",
            id, first, second, winner, reason);
        insert.ExecuteNonQuery();
    }

    public int ImportLegacy(string sourceFile, string owner)
    {
        using var db = Open();
        using var ownerQuery = Query(db, null, "SELECT 1 FROM profiles WHERE id=$0", owner);
        if (ownerQuery.ExecuteScalar() == null)
            throw new RequestError(404, "대상 프로필을 확인하세요.");

        // 원본을 읽기 전용으로 열고 실제 가져오기는 별도 백업본에서 진행한다.
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = sourceFile,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        source.Open();
        string backupFile = Path.Combine(Path.GetDirectoryName(db.DataSource)!, $"legacy-{Guid.NewGuid():N}.sqlite");
        using var backup = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = backupFile,
            Pooling = false
        }.ToString());
        backup.Open();
        source.BackupDatabase(backup);
        using var query = Query(backup, null,
            "SELECT deck,code FROM deck_cards ORDER BY deck,slot");
        var decks = ReadDecks(query);
        using var count = Query(backup, null, "SELECT count(*) FROM decks");
        if (decks.Count != (long)count.ExecuteScalar()!)
            throw new RequestError(400, "기존 데이터의 덱 개수와 구성이 일치하지 않습니다.");

        using var transaction = db.BeginTransaction();
        foreach (Deck deck in decks)
            Save(db, transaction, owner, deck with { Name = Wire.Name(deck.Name) }, true);
        transaction.Commit();
        return decks.Count;
    }
}

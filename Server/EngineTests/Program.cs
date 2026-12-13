using System.Runtime.CompilerServices;
using System.Text.Json;
using Swordcraft;

// No Unity scene, socket or database is needed for these rule tests.
internal static class Program
{
    private const int VomTag = 1, Pflug = 2, Ochs = 4, Alber = 8;
    private static readonly JsonSerializerOptions json = new() { IncludeFields = true };
    private static readonly CardDefinition[] cards = Load();
    private static int passed;

    private static CardDefinition[] Load()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cards.json")));
        return file.RootElement.GetProperty("cards").Deserialize<CardDefinition[]>(json);
    }

    private static void Check(bool success, [CallerArgumentExpression(nameof(success))] string test = null)
    {
        if (!success) throw new InvalidOperationException(test);
    }

    private static void Run(string name, Action test)
    {
        test();
        Console.WriteLine("PASS " + name);
        passed++;
    }

    // Preserve deck order so each test specifies opening cards, not magic random seeds.
    private sealed class OrderedDraw : Random
    {
        public override int Next(int maxValue) => 0;
    }

    private static string[] Deck(string first, string second, string third)
    {
        List<string> result = new() { first, second, third };
        foreach (string code in DeckValidator.StarterDeck)
        {
            if (result.Count == 11) break;
            if (result.Count(current => current == code) < 3) result.Add(code);
        }
        return result.ToArray();
    }

    private static void Play(DuelEngine game, int seat, string type = "Open", int posture = 0)
    {
        DuelSnapshot state = game.View(seat);
        DuelCommand command = new() { requestId = state.requestId, type = type, posture = posture };
        if (type == "Plan") command.cards = new[] { 0, 1, 2 };
        if (!game.TryApply(seat, command))
            throw new InvalidOperationException($"Seat {seat}, {type} on {state.request} {state.reason}\n" +
                string.Join("\n", state.log));
    }

    private static DuelEngine Start(string lead, string response, int a = VomTag, int b = VomTag,
        string leadNext = "Haeng", string responseNext = "Krumphau", string third = "Boudun",
        CardDefinition[] definitions = null)
    {
        DuelEngine game = new(definitions ?? cards, Deck(lead, leadNext, third),
            Deck(response, responseNext, "Haeng"), new OrderedDraw());
        Play(game, 1, "Posture", a);
        Play(game, 2, "Posture", b);
        Play(game, 1, "Plan");
        Play(game, 2, "Plan");
        return game;
    }

    private static void BothOpen(DuelEngine game)
    {
        Play(game, 1);
        Play(game, 2);
    }

    private static void Main()
    {
        Run("Catalog and deck constraints", () =>
        {
            Check(cards.Length == 15);
            Check(DeckValidator.IsValid(DeckValidator.StarterDeck));
            Check(!DeckValidator.IsValid(null));
            foreach (string code in new[] { "OchsAttack", "Unknown", "0", null, "Jonhau" })
            {
                string[] deck = DeckValidator.StarterDeck;
                deck[3] = deck[4] = code;
                Check(!DeckValidator.IsValid(deck));
            }
            Check(!DeckValidator.IsValid(DeckValidator.StarterDeck.Take(10).ToArray()));
        });

        Run("Simultaneous plans have seat-specific request IDs and reject stale/invalid inputs", () =>
        {
            string[] deck = DeckValidator.StarterDeck;
            DuelEngine game = new(cards, deck, deck, new OrderedDraw());
            Check(game.View(1).hand.Length == 5 && game.View(1).self.deckCount == 6);
            DuelCommand opening = new() { type = "Posture", requestId = game.View(1).requestId, posture = VomTag };
            Check(!game.TryApply(2, opening));
            Check(!game.TryApply(0, opening));
            Check(game.TryApply(1, opening));
            Check(!game.TryApply(1, opening));
            Play(game, 2, "Posture", Alber);

            int before = game.View(1).revision;
            int id = game.View(1).requestId;
            foreach (int[] invalid in new int[][] { null, new[] { 0, 0, 1 }, new[] { 0, 1, 5 }, new[] { -1, 1, 2 }, new[] { 0, 1 } })
                Check(!game.TryApply(1, new DuelCommand { type = "Plan", cards = invalid, requestId = id }));
            Check(before == game.View(1).revision && game.View(1).hand.Length == 5);
            Play(game, 2, "Plan");
            Check(game.View(1).requestId == id && game.View(1).opponent.confirmed);
            Check(game.View(1).opponent.plans.All(string.IsNullOrEmpty));
            Check(game.View(1).opponent.originals.All(string.IsNullOrEmpty));
            Play(game, 1, "Plan");
            Check(game.View(1).request == "Deploy");
            Check(game.View(1).hand.Length == 2);
        });

        Run("Snapshots and sessions are isolated, including abort", () =>
        {
            DuelEngine a = Start("Jonhau", "Johnhoot");
            DuelEngine b = Start("Jonhau", "Johnhoot");
            string before = JsonSerializer.Serialize(b.View(1), json);
            DuelSnapshot snapshot = b.View(1);
            snapshot.self.originals[0] = "tampered";
            snapshot.self.damageBuff[0] = 100;
            snapshot.hand[0] = "tampered";
            Play(a, 1);
            a.Abort();
            Check(a.View(1).winner == 0 && a.View(2).phase == "GameOver");
            Check(JsonSerializer.Serialize(b.View(1), json) == before);
            Play(b, 1);
            Check(b.View(2).opponent.plans[0] == "Jonhau");
        });

        Run("Jonhau ignores reduction and disables Johnhoot before action", () =>
        {
            DuelEngine game = Start("Jonhau", "Johnhoot", VomTag, Pflug);
            BothOpen(game);
            DuelSnapshot response = game.View(2);
            Check(response.self.hp == 6 && response.self.disabled[0]);
            Check(!response.self.protectedCard[1] && response.self.posture == Pflug);
            Check(response.opponent.posture == Alber);
        });

        Run("Johnhoot weakens downward cuts before taking damage", () =>
        {
            DuelEngine game = Start("Johnhoot", "Shaitelhau");
            BothOpen(game);
            Check(game.View(1).self.hp == 9 && !game.View(1).self.protectedCard[1]);
            Check(game.View(2).reason == "Finish");
        });

        Run("Johnhoot protects next attack and increases its damage", () =>
        {
            DuelEngine game = Start("Johnhoot", "Krumphau", leadNext: "Jonhau", responseNext: "Haeng");
            BothOpen(game);
            Check(game.View(1).self.protectedCard[1] && game.View(1).self.damageBuff[1] == 1);
            BothOpen(game);
            Check(game.View(2).self.hp == 5);
        });

        Run("Shulschel reduces and reflects, and gives the next stab +2", () =>
        {
            DuelEngine game = Start("Shulschel", "Rangote", VomTag, Ochs, "Rangote", "Johnhoot");
            BothOpen(game);
            DuelSnapshot view = game.View(1);
            Check(view.self.hp == 9 && view.opponent.hp == 9);
            Check(view.self.posture == Pflug && view.self.stabBuff[1] == 2);
            Play(game, 2, "Posture", Ochs);
            BothOpen(game);
            Check(game.View(2).self.hp == 5);
            Check(game.View(1).self.posture == Ochs);
        });

        Run("Duhbacel resists Krumphau and gains its own damage bonus", () =>
        {
            DuelEngine game = Start("Duhbacel", "Krumphau", Ochs);
            BothOpen(game);
            DuelSnapshot view = game.View(1);
            Check(view.self.damageBuff[0] == 2 && !view.self.invalidated[0]);
            Check(view.opponent.hp == 7 && view.reason == "Finish");
            Check(!game.TryApply(1, new DuelCommand { type = "Posture", requestId = view.requestId, posture = 6 }));
            Check(!game.TryApply(1, new DuelCommand { type = "Posture", requestId = view.requestId, posture = Alber }));
        });

        Run("Velpuren forbids turning and allows a posture choice only on resistance", () =>
        {
            DuelEngine game = Start("Velpuren", "Krumphau");
            Play(game, 1);
            Check(!game.View(2).canTurn && game.View(2).canOpen);
            Check(!game.TryApply(2, new DuelCommand { type = "Turn", requestId = game.View(2).requestId }));
            Play(game, 2);
            Check(game.View(1).reason == "Effect" && game.View(1).self.posture == Alber);
            game = Start("Velpuren", "Shulschel");
            BothOpen(game);
            Check(game.View(1).slot == 1 && game.View(1).self.posture == VomTag);
        });

        Run("Turn restrictions never apply retroactively or twice through a copy", () =>
        {
            foreach (string reply in new[] { "Velpuren", "Dupliaren" })
            {
                DuelEngine game = Start("Jonhau", reply);
                Play(game, 1, "Turn");
                Play(game, 1, "Posture", Ochs);
                Play(game, 2);
                DuelSnapshot state = game.View(1);
                Check(state.opponent.hp == 8 && !state.self.cannotTurn[0]);
                Check(!state.log.Any(line => line.Contains("꺾기 금지")));

                game = Start("Johnhoot", reply);
                BothOpen(game);
                Check(!game.View(2).opponent.cannotTurn[0]);
            }

            DuelEngine copy = Start("Velpuren", "Krumphau", leadNext: "Dupliaren");
            BothOpen(copy);
            Play(copy, 1, "Posture", VomTag);
            Play(copy, 1);
            Check(!copy.View(2).canTurn && copy.View(2).opponent.plans[1] == "Velpuren");
            Check(copy.View(2).log.Count(line => line.Contains("꺾기 금지")) == 2);
        });

        Run("Boudun undoes turned Ochs and copies chosen posture", () =>
        {
            DuelEngine game = Start("Boudun", "Velpuren");
            Play(game, 1);
            Play(game, 2, "Turn");
            Play(game, 2, "Posture", Ochs);
            Check(game.View(2).self.invalidated[0] && game.View(2).self.hp == 10);
            Check(game.View(2).self.posture == VomTag && game.View(1).reason == "Effect");
            Play(game, 1, "Posture", Alber);
            Check(game.View(2).self.posture == Alber);
        });

        Run("Boudun blocks a responding action's reveal effect", () =>
        {
            DuelEngine game = Start("Boudun", "Shulschel");
            BothOpen(game);
            Check(game.View(2).self.invalidated[0] && game.View(2).self.stabBuff[1] == 0);
            Check(game.View(2).self.posture == VomTag);
        });

        Run("Shaitelhau invalidates the rising cut before its guard triggers", () =>
        {
            DuelEngine game = Start("Shaitelhau", "Aufschtraechen", VomTag, Alber);
            BothOpen(game);
            Check(game.View(2).self.invalidated[0] && game.View(2).self.hp == 7);
            Check(game.View(1).postures == (Pflug | Alber));
        });

        Run("Aufschtraechen pays the next-slot penalty unless it stops an attack", () =>
        {
            DuelEngine game = Start("Aufschtraechen", "Johnhoot", Alber);
            BothOpen(game);
            Check(game.View(1).self.disabled[1] && game.View(1).self.deployments[1] == 3);
            game = Start("Aufschtraechen", "Jonhau", Alber);
            BothOpen(game);
            Check(!game.View(1).self.disabled[1] && game.View(2).self.invalidated[0]);
        });

        Run("Haeng intercepts a downward cut and wins the next lead", () =>
        {
            DuelEngine game = Start("Jonhau", "Haeng");
            BothOpen(game);
            Check(game.View(1).self.hp == 10 && game.View(1).self.posture == Alber);
            Check(game.View(2).first == 2 && game.View(2).request == "Deploy");
        });

        Run("Haeng only changes the following slot, never the next turn", () =>
        {
            DuelEngine game = Start("Jonhau", "Haeng", leadNext: "Johnhoot", responseNext: "Krumphau", third: "Jonhau");
            BothOpen(game);
            Check(game.View(2).first == 2);
            Play(game, 2);
            Play(game, 1);
            Check(game.View(1).first == 1 && game.View(1).slot == 2);

            game = Start("Krumphau", "Haeng", leadNext: "Haeng", responseNext: "Krumphau", third: "Jonhau");
            BothOpen(game);
            BothOpen(game);
            BothOpen(game);
            Check(game.View(1).self.posture == Alber && game.View(1).turn == 2 && game.View(1).first == 2);
        });

        Run("Krumphau cancels 2 damage and disables the next slot", () =>
        {
            DuelEngine game = Start("Krumphau", "Rangote", VomTag, Ochs);
            BothOpen(game);
            Check(game.View(2).self.invalidated[0] && game.View(2).self.disabled[1]);
            game = Start("Krumphau", "Jonhau");
            BothOpen(game);
            Check(!game.View(2).self.invalidated[0] && !game.View(2).self.disabled[1]);
        });

        Run("Ochs from a turn is an attack, a normal posture change is not", () =>
        {
            DuelEngine game = Start("Krumphau", "Rangote", VomTag, VomTag);
            Play(game, 1);
            Check(game.View(2).reason == "Turn");
            Play(game, 2, "Posture", Ochs);
            Check(game.View(2).self.posture == Ochs && game.View(2).self.invalidated[0]);
            Check(game.View(1).opponent.plans[0] == "OchsAttack" && game.View(1).opponent.originals[0] == "");
            Check(game.View(1).self.hp == 10);

            game = Start("Rangote", "Boudun", Pflug);
            BothOpen(game);
            Check(game.View(1).self.posture == Ochs && game.View(2).self.hp == 8);
        });

        Run("Two turned Ochs do not invalidate each other", () =>
        {
            DuelEngine game = Start("Jonhau", "Jonhau", Pflug, Ochs);
            Check((game.View(1).postures & Pflug) == 0);
            Play(game, 1, "Posture", Ochs);
            Play(game, 2, "Posture", Ochs);
            Check(game.View(1).self.hp == 10 && game.View(2).self.hp == 8);
        });

        Run("Identical opened cards cancel each other", () =>
        {
            DuelEngine game = Start("Jonhau", "Jonhau");
            BothOpen(game);
            Check(game.View(1).self.invalidated[0] && game.View(2).self.invalidated[0]);
            Check(game.View(2).self.hp == 10);
        });

        Run("Zverkhau stops attacks from VomTag while actions stay active", () =>
        {
            DuelEngine game = Start("Zverkhau", "Shilhau", Ochs);
            BothOpen(game);
            Check(game.View(2).self.invalidated[0]);
            game = Start("Zverkhau", "Johnhoot", Ochs);
            BothOpen(game);
            Check(!game.View(2).self.invalidated[0]);
        });

        Run("Shilhau guards against stabs", () =>
        {
            DuelEngine game = Start("Shilhau", "Rangote", VomTag, Ochs);
            BothOpen(game);
            Check(game.View(2).self.invalidated[0]);
        });

        Run("Dupliaren uses the previous original, leaving turned original hidden", () =>
        {
            DuelEngine game = Start("Jonhau", "Johnhoot", leadNext: "Dupliaren", responseNext: "Johnhoot");
            Play(game, 1, "Turn");
            Play(game, 1, "Posture", VomTag);
            Play(game, 2);
            Check(game.View(2).opponent.plans[0] == "");
            Play(game, 1);
            DuelSnapshot state = game.View(2);
            Check(state.opponent.plans[0] == "" && state.opponent.plans[1] == "Jonhau");
            Check(state.opponent.originals[1] == "Dupliaren" && !state.canTurn);
            Play(game, 2);
            Check(game.View(2).self.hp == 6);
        });

        Run("Dupliaren cannot repeat itself or copy an attack from the wrong posture", () =>
        {
            DuelEngine game = Start("Dupliaren", "Haeng", leadNext: "Dupliaren", responseNext: "Jonhau");
            BothOpen(game);
            Play(game, 1);
            Check(game.View(2).opponent.plans[1] == "Dupliaren" && !game.View(2).canTurn);
            game = Start("Jonhau", "Krumphau", leadNext: "Dupliaren", responseNext: "Johnhoot");
            BothOpen(game);
            Play(game, 1);
            Check(game.View(2).opponent.plans[1] == "Dupliaren" && !game.View(2).canTurn);
        });

        Run("Dupliaren copies action effects; only original cards enter the discard pile", () =>
        {
            DuelEngine game = Start("Johnhoot", "Haeng", leadNext: "Dupliaren", responseNext: "Haeng", third: "Haeng");
            BothOpen(game);
            BothOpen(game);
            Check(game.View(1).self.protectedCard[2]);
            BothOpen(game);
            Check(game.View(2).opponent.discards.SequenceEqual(new[] { "Johnhoot", "Dupliaren", "Haeng" }));
            Check(game.View(1).hand.Length == 5 && game.View(2).first == 2);
        });

        Run("Three turns recycle hidden cards without revealing them", () =>
        {
            DuelEngine game = Start("Rangote", "Shulschel", Ochs, Pflug);
            for (int i = 0; i < 100 && game.View(1).turn < 4; i++)
            {
                DuelSnapshot s = game.View(1);
                if (s.request == "") s = game.View(2);
                if (s.request == "Plan") Play(game, s.seat, "Plan");
                else if (s.request == "Deploy") Play(game, s.seat, "Turn");
                else Play(game, s.seat, "Posture", VomTag);
                Check(game.View(1).opponent.discards.All(string.IsNullOrEmpty));
            }
            DuelSnapshot final = game.View(1);
            Check(final.turn == 4 && final.self.deckCount == 6 && final.self.discardCount == 0);
            Check(final.hand.Length == 5 && final.log.Length <= 60);
        });

        Run("Immediate lethal damage stops all later actions and locks result", () =>
        {
            CardDefinition[] modified = Load();
            modified.Single(c => c.code == "Jonhau").damage = 12;
            DuelEngine game = new(modified, Deck("Jonhau", "Haeng", "Boudun"),
                Deck("Shulschel", "Haeng", "Velpuren"), new OrderedDraw());
            Play(game, 1, "Posture", VomTag);
            Play(game, 2, "Posture", VomTag);
            Play(game, 1, "Plan");
            Play(game, 2, "Plan");
            BothOpen(game);
            var after = game.View(1);
            Check(after.phase == "GameOver" && after.winner == 1 && after.slot == 0);
            Check(after.self.hp == 10 && after.opponent.hp == 0);
            Check(!game.TryApply(1, new DuelCommand { type = "Open" }));
            game.Abort();
            Check(game.View(1).winner == 1 && game.View(1).revision == after.revision);
        });

        Run("Illegal stance and blocked turning skip a slot without revealing it", () =>
        {
            DuelEngine game = Start("Velpuren", "Jonhau", VomTag, Ochs);
            Play(game, 1);
            DuelSnapshot state = game.View(1);
            Check(state.opponent.deployments[0] == 3 && state.opponent.disabled[0]);
            Check(state.opponent.originals[0] == "" && state.opponent.plans[0] == "");
            Check(state.opponent.hp == 9);
        });

        Run("A forced turn reveals no reason or card identity to the other seat", () =>
        {
            DuelEngine game = Start("Duhbacel", "Haeng");
            Check(game.View(1).reason == "Turn");
            Check(game.View(2).request == "" && game.View(2).reason == "");
            Check(game.View(2).opponent.plans[0] == "");
            Check(!game.View(2).log.Any(line => line.Contains("두히백셀")));
        });

        Run("The local and server sides can replay one command stream", () =>
        {
            string[] deck = DeckValidator.StarterDeck;
            DuelEngine a = new(cards, deck, deck, 839);
            DuelEngine b = new(cards.Reverse().ToArray(), deck, deck, 839);
            BotPlayerAgent bot = new(cards, 2, 840);
            for (int i = 0; i < 500; i++)
            {
                var state = a.View(1);
                if (state.phase == "GameOver") break;
                if (state.request == "") state = a.View(2);
                var choice = bot.Choose(state);
                Check(a.TryApply(state.seat, choice));
                Check(b.TryApply(state.seat, choice));
                foreach (int seat in new[] { 1, 2 })
                    Check(JsonSerializer.Serialize(a.View(seat), json) == JsonSerializer.Serialize(b.View(seat), json));
            }
            Check(a.View(1).winner != 0);
        });

        Run("Defensive hands can still win using turned Ochs", () =>
        {
            string[] deck = { "Johnhoot", "Haeng", "Shulschel", "Krumphau", "Boudun", "Boudun",
                "Shulschel", "Krumphau", "Johnhoot", "Haeng", "Johnhoot" };
            DuelEngine game = new(cards, deck, deck, 200);
            BotPlayerAgent bot = new(cards, 1, 286);
            for (int i = 0; i < 500; i++)
            {
                var state = game.View(1);
                if (state.phase == "GameOver") break;
                if (state.request == "") state = game.View(2);
                Check(game.TryApply(state.seat, bot.Choose(state)));
            }
            Check(game.View(1).winner != 0);
        });

        Run("Hard bot survives a lethal turned Ochs using Pflug", () =>
        {
            CardDefinition[] definitions = Load();
            definitions.Single(card => card.code == "Jonhau").damage = 8;
            DuelEngine game = Start("Jonhau", "Johnhoot", VomTag, Ochs,
                "Jonhau", "Jonhau", definitions: definitions);
            BothOpen(game);
            Play(game, 1, "Posture", Ochs);
            DuelSnapshot state = game.View(2);
            Check(state.reason == "Turn" && state.self.hp == 2);
            Check(state.opponent.originals[1] == "" && state.opponent.plans[1] == "OchsAttack");
            BotPlayerAgent bot = new(definitions, 2, 3);
            DuelCommand reply = bot.Choose(state);
            Check(reply.posture == Pflug && game.TryApply(2, reply));
            Check(game.View(2).self.hp == 1 && game.View(2).winner == 0);
        });

        Run("Hard bot chooses an immediate win over opening Shulschel", () =>
        {
            CardDefinition[] definitions = Load();
            definitions.Single(card => card.code == "Jonhau").damage = 9;
            DuelEngine game = Start("Johnhoot", "Jonhau", leadNext: "Johnhoot",
                responseNext: "Shulschel", definitions: definitions);
            BothOpen(game);
            Play(game, 1);
            DuelSnapshot state = game.View(2);
            Check(state.opponent.hp == 1 && state.canOpen && state.canTurn);
            BotPlayerAgent bot = new(definitions, 2, 6);
            string before = JsonSerializer.Serialize(state, json);
            DuelCommand reply = bot.Choose(state);
            Check(before == JsonSerializer.Serialize(state, json));
            Check(reply.type == "Turn" && game.TryApply(2, reply));
            reply = bot.Choose(game.View(2));
            Check(reply.posture == Ochs && game.TryApply(2, reply));
            Check(game.View(2).winner == 2);
        });

        Run("Easy bot uses a legal attack before random follow-ups", () =>
        {
            string[] deck = Deck("Johnhoot", "Haeng", "Jonhau");
            DuelEngine game = new(cards, deck, deck, new OrderedDraw());
            Play(game, 1, "Posture", VomTag);
            Play(game, 2, "Posture", VomTag);
            DuelSnapshot state = game.View(1);
            BotPlayerAgent bot = new(cards, 0, 77);
            DuelCommand plan = bot.Choose(state);
            Check(state.hand[plan.cards[0]] == "Jonhau" && game.TryApply(1, plan));
            Play(game, 2, "Plan");
            Check(bot.Choose(game.View(1)).type == "Open");
        });

        Run("Seeded three-level bot tournament, score lock and instance isolation", TestTournament);
        Console.WriteLine($"{passed} engine checks passed.");
    }

    private static void TestTournament()
    {
        var results = new int[3];
        for (int seed = 0; seed < 300; seed++)
        {
            string[] deck = DeckValidator.StarterDeck;
            DuelEngine game = new(cards, deck, deck, seed);
            BotPlayerAgent agent1 = new(cards, seed % 3, seed);
            BotPlayerAgent agent2 = new(cards, seed / 3 % 3, seed + 1000);
            for (int i = 0; i < 500; i++)
            {
                var state = game.View(1);
                if (state.phase == "GameOver") break;
                if (state.request == "") state = game.View(2);
                Check(state.request.Length > 0);
                Check(state.hand.Length + state.self.deckCount + state.self.discardCount +
                    (state.self.confirmed ? 3 : 0) == 11);
                var agent = state.seat == 1 ? agent1 : agent2;
                DuelCommand command = agent.Choose(state);
                Check(game.TryApply(state.seat, command));
                Check(!game.TryApply(state.seat, command));
            }
            var final = game.View(1);
            if (final.winner == 0) throw new InvalidOperationException($"Stalled at seed {seed}");
            results[final.winner]++;
            Check(final.phase == "GameOver" && game.View(2).winner == final.winner);
        }
        Console.WriteLine($"{results[1] + results[2]} seeded bot matches finished.");
    }
}

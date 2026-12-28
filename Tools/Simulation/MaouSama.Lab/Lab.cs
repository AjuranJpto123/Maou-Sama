using MaouSama.Core;

/// <summary>Les expériences du laboratoire.</summary>
static class Lab
{
    /// <summary>Où le cerveau de base est exporté pour le jeu.</summary>
    public static string BaseBrainPath => Path.GetFullPath(Path.Combine(FindProjectRoot(), "Assets", "StreamingAssets", "MaouSama", "player_model_base.nnb"));

    // ==================================================================
    //  1. Équilibrage
    // ==================================================================
    public static void Balance(int fightsPerProfile)
    {
        Title($"ÉQUILIBRAGE — {fightsPerProfile} combats par style, contre le Roi Démon à règles fixes");
        Console.WriteLine("  Style      │ Boss gagne │ Durée moy. │ PV boss restants │ PV héros restants │ Parades/combat");
        Console.WriteLine("─────────────┼────────────┼────────────┼──────────────────┼───────────────────┼───────────────");

        double totalWins = 0;
        foreach (BotProfile profile in BotProfile.All)
        {
            var stats = new Stats();
            for (int k = 0; k < fightsPerProfile; k++)
                stats.Add(FightRunner.Run(new CombatSettings(), new StyleBot(profile, 1000 + k), new RuleBasedBoss(2000 + k)));
            totalWins += stats.BossWinRate;
            Console.WriteLine($"  {profile.name,-10} │ {stats.BossWinRate,9:P0} │ {stats.Duration,8:0.0} s │ {stats.BossHp,16:0} │ {stats.HeroHp,17:0} │ {stats.Parries,13:0.0}");
        }
        Console.WriteLine($"\n  Moyenne : le Roi Démon à règles gagne {totalWins / BotProfile.All.Length:P0} des combats.");
    }

    // ==================================================================
    //  2. Entraînement du cerveau de base
    // ==================================================================
    public static PlayerModel TrainBase(int fightsPerProfile)
    {
        Title($"ENTRAÎNEMENT DU CERVEAU DE BASE — {fightsPerProfile} combats par style");

        var train = new SampleSet();
        var testPerProfile = new Dictionary<string, SampleSet>();
        foreach (BotProfile profile in BotProfile.All)
        {
            var recorder = new ObservationRecorder(train);
            for (int k = 0; k < fightsPerProfile; k++)
                FightRunner.Run(new CombatSettings(), new StyleBot(profile, 3000 + k), new RuleBasedBoss(4000 + k), recorder);

            var test = new ObservationRecorder();
            for (int k = 0; k < 20; k++)
                FightRunner.Run(new CombatSettings(), new StyleBot(profile, 9000 + k), new RuleBasedBoss(9500 + k), test);
            testPerProfile[profile.name] = test.Samples;
        }

        // Le joueur "Étrange" aussi : plus le cerveau de base a vu de styles différents, mieux il généralise.
        var strange = new ObservationRecorder(train);
        for (int k = 0; k < fightsPerProfile; k++)
            FightRunner.Run(new CombatSettings(), new HabitBot(5000 + k), new RuleBasedBoss(5500 + k), strange);
        var strangeTest = new ObservationRecorder();
        for (int k = 0; k < 20; k++)
            FightRunner.Run(new CombatSettings(), new HabitBot(9800 + k), new RuleBasedBoss(9900 + k), strangeTest);
        testPerProfile["Étrange"] = strangeTest.Samples;

        int[] counts = train.CountPerAction();
        Console.WriteLine($"  {train.Count:N0} exemples : " + string.Join(", ",
            Enumerable.Range(0, ActionCounts.Hero).Select(a => $"{(HeroAction)a} {counts[a] * 100.0 / train.Count:0}%")));

        PlayerModel model = PlayerModel.CreateNew(seed: 42);
        Console.WriteLine("\n  Époque │ Perte");
        for (int round = 1; round <= 6; round++)
        {
            double loss = model.Train(train, epochs: 5, learningRate: 0.05, batchSize: 32, seed: round);
            Console.WriteLine($"  {round * 5,6} │ {loss:0.0000}");
        }

        Console.WriteLine("\n  Précision sur des combats jamais vus (prédire la prochaine action du joueur) :");
        Console.WriteLine("  Style      │ Cerveau │ Toujours répondre l'action la plus fréquente");
        foreach (var (name, test) in testPerProfile)
        {
            int[] c = test.CountPerAction();
            double baseline = (double)c.Max() / test.Count;
            Console.WriteLine($"  {name,-10} │ {model.Accuracy(test),6:P0} │ {baseline,6:P0}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(BaseBrainPath)!);
        File.WriteAllBytes(BaseBrainPath, model.ToBytes());
        Console.WriteLine($"\n  Cerveau de base exporté : {BaseBrainPath}");

        // Les exemples de "révision" utilisés dans le jeu entre deux cycles (10 000 tirés au hasard).
        var random = new Random(7);
        var rehearsal = new SampleSet();
        for (int k = 0; k < Math.Min(10000, train.Count); k++)
        {
            int index = random.Next(train.Count);
            rehearsal.Add(train.Features[index], train.Labels[index]);
        }
        string rehearsalPath = Path.Combine(Path.GetDirectoryName(BaseBrainPath)!, "rehearsal.bin");
        File.WriteAllBytes(rehearsalPath, rehearsal.ToBytes());
        Console.WriteLine($"  Exemples de révision exportés : {rehearsalPath} ({rehearsal.Count:N0})");
        return model;
    }

    // ==================================================================
    //  3. Le Roi Démon s'adapte-t-il ?
    // ==================================================================
    /// <summary>
    /// Pour chaque style de joueur, on rejoue ce qui se passe dans le jeu : cycle après cycle,
    /// le Roi Démon combat, enregistre le joueur, puis s'entraîne sur ce qu'il a vu avant le combat suivant.
    /// On compare à un Roi Démon à règles fixes. Chaque chiffre est une moyenne sur plusieurs "parties" (graines).
    /// </summary>
    public static void Adapt(int games)
    {
        const int Cycles = 8;
        Title($"ADAPTATION — {Cycles} cycles par partie, {games} parties par style");
        Console.WriteLine("  Test honnête : pour chaque style, le cerveau de base est entraîné SANS ce style (joueur inconnu).");
        Console.WriteLine("  La clairvoyance du boss suit la courbe du jeu : " +
                          string.Join(" → ", Enumerable.Range(1, Cycles).Select(c => $"{AdaptiveBoss.InsightForCycle(c):0.00}")));
        Console.WriteLine();
        Console.WriteLine("  Style      │ Règles │ Adaptatif c1 │ c2-3 │ c4-5 │ c6-8 │ Sans apprendre c6-8 │ Prédiction c1 → c8 │ Flair attaques c1 → c8");
        Console.WriteLine("─────────────┼────────┼──────────────┼──────┼──────┼──────┼─────────────────────┼────────────────────┼───────────────────────");

        // Les joueurs testés : chaque style (cerveau de base appris sans lui), puis le joueur aux habitudes étranges.
        var players = BotProfile.All
            .Select(p => (Name: p.name, Excluded: p.name, Make: (Func<int, IHeroPilot>)(seed => new StyleBot(p, seed))))
            .Append((Name: "Étrange", Excluded: "", Make: seed => new HabitBot(seed)))
            .ToList();

        foreach (var player in players)
        {
            // Cerveau de base sans ce joueur.
            var others = new SampleSet();
            foreach (BotProfile other in BotProfile.All.Where(p => p.name != player.Excluded))
            {
                var rec = new ObservationRecorder(others);
                for (int k = 0; k < 40; k++)
                    FightRunner.Run(new CombatSettings(), new StyleBot(other, 3000 + k), new RuleBasedBoss(4000 + k), rec);
            }
            PlayerModel baseModel = PlayerModel.CreateNew(seed: 42);
            baseModel.Train(others, epochs: 20, learningRate: 0.05, batchSize: 32, seed: 1);
            var profile = new { name = player.Name };

            var rule = new Stats();
            var perCycle = new Stats[Cycles];
            var accuracy = new double[Cycles];
            var attackRecall = new double[Cycles];
            var frozen = new Stats[Cycles];
            for (int c = 0; c < Cycles; c++)
            {
                perCycle[c] = new Stats();
                frozen[c] = new Stats();
            }

            for (int g = 0; g < games; g++)
            {
                // Référence : le même joueur contre le boss à règles.
                for (int c = 0; c < Cycles; c++)
                    rule.Add(FightRunner.Run(new CombatSettings(), player.Make(50000 + g * 100 + c), new RuleBasedBoss(60000 + g * 100 + c)));

                // Le boss adaptatif : un cerveau propre à ce joueur, qui apprend entre les cycles.
                PlayerModel model = baseModel.Clone();
                var memory = new SampleSet();
                for (int c = 0; c < Cycles; c++)
                {
                    var recorder = new ObservationRecorder();
                    var boss = new AdaptiveBoss(model, 70000 + g * 100 + c) { Insight = AdaptiveBoss.InsightForCycle(c + 1) };
                    FightResult result = FightRunner.Run(new CombatSettings(), player.Make(50000 + g * 100 + c), boss, recorder);
                    perCycle[c].Add(result);

                    // Qualité des prédictions AVANT d'apprendre ce combat.
                    accuracy[c] += model.Accuracy(recorder.Samples) / games;
                    attackRecall[c] += AttackRecall(model, recorder.Samples) / games;
                    memory.AddRange(recorder.Samples);
                    memory.KeepLast(20000);
                    AdaptBetweenCycles(model, memory, others, seed: g * 100 + c);

                    // Témoin : même clairvoyance, même hasard, mais le cerveau de base ne bouge jamais.
                    var frozenBoss = new AdaptiveBoss(baseModel, 70000 + g * 100 + c) { Insight = AdaptiveBoss.InsightForCycle(c + 1) };
                    frozen[c].Add(FightRunner.Run(new CombatSettings(), player.Make(50000 + g * 100 + c), frozenBoss));
                }
            }

            double early = Stats.WinRate(perCycle, 1, 2), mid = Stats.WinRate(perCycle, 3, 4), late = Stats.WinRate(perCycle, 5, 7);
            double frozenLate = Stats.WinRate(frozen, 5, 7);
            Console.WriteLine($"  {profile.name,-10} │ {rule.BossWinRate,5:P0} │ {perCycle[0].BossWinRate,11:P0} │ {early,4:P0} │ {mid,4:P0} │ {late,4:P0} │ {frozenLate,19:P0} │ {accuracy[0],8:P0} → {accuracy[Cycles - 1],-6:P0} │ ×{attackRecall[0],4:0.0} → ×{attackRecall[Cycles - 1]:0.0}");
        }
        Console.WriteLine("\n  « Sans apprendre » : même boss, même clairvoyance, mais son cerveau ne s'entraîne pas entre les cycles.");
        Console.WriteLine("  « Flair attaques » : juste avant une attaque du joueur, la probabilité que le cerveau lui donnait,");
        Console.WriteLine("  divisée par sa fréquence habituelle (×1 = il ne la voyait pas venir, ×3 = trois fois plus probable que d'habitude).");
    }

    /// <summary>
    /// "Flair" pour les attaques : moyenne, sur les attaques réelles, de p(attaque prédite) / fréquence de cette attaque.
    /// </summary>
    public static double AttackRecall(PlayerModel model, SampleSet data)
    {
        int[] counts = data.CountPerAction();
        double total = 0;
        int attacks = 0;
        for (int k = 0; k < data.Count; k++)
        {
            int label = data.Labels[k];
            if (label < (int)HeroAction.Strike) continue;
            double frequency = (double)counts[label] / data.Count;
            total += model.Predict(data.Features[k])[label] / frequency;
            attacks++;
        }
        return attacks == 0 ? 0 : total / attacks;
    }

    /// <summary>Ce que fait le jeu entre deux cycles (même code que dans Unity : PlayerTraining.AdaptBetweenCycles).</summary>
    public static void AdaptBetweenCycles(PlayerModel model, SampleSet memory, SampleSet rehearsal, int seed)
    {
        PlayerTraining.AdaptBetweenCycles(model, memory, rehearsal, seed);
    }

    // ==================================================================
    //  Outils
    // ==================================================================
    private sealed class Stats
    {
        private int fights, bossWins;
        private double duration, bossHp, heroHp, parries;

        public double BossWinRate => fights == 0 ? 0 : (double)bossWins / fights;

        public static double WinRate(Stats[] cycles, int from, int to)
        {
            int f = 0, w = 0;
            for (int c = from; c <= to; c++)
            {
                f += cycles[c].fights;
                w += cycles[c].bossWins;
            }
            return f == 0 ? 0 : (double)w / f;
        }
        public double Duration => duration / Math.Max(fights, 1);
        public double BossHp => bossHp / Math.Max(fights, 1);
        public double HeroHp => heroHp / Math.Max(fights, 1);
        public double Parries => parries / Math.Max(fights, 1);

        public void Add(FightResult r)
        {
            fights++;
            if (r.BossWon) bossWins++;
            duration += r.Duration;
            bossHp += r.BossHealthLeft;
            heroHp += r.HeroHealthLeft;
            parries += r.Parries;
        }
    }

    private static void Title(string text)
    {
        Console.WriteLine();
        Console.WriteLine(text);
        Console.WriteLine(new string('═', Math.Min(text.Length, 100)));
    }

    /// <summary>Le dossier du projet Unity (celui qui contient Assets).</summary>
    private static string FindProjectRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
        return dir?.FullName ?? Directory.GetCurrentDirectory();
    }
}

using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// The labels and explanations of all settings, each only here: the same setting has the same text everywhere. A field that needs a
/// more exact label, for example that of one stage, takes the text <c>with</c> another one.
/// </summary>
internal static class SettingTexts
{
    public static readonly SettingText Preset = new(
        "Preset",
        "Fills the form with saved settings. You can change every value afterwards; the preset itself does not change.");

    // The map and the episode.
    private const string SizeOfMap =
        "Size of the map in cells. On a larger map the way to the exit is longer, so the hero usually needs more turns.";

    public static readonly SettingText Width = new("Width", SizeOfMap);

    public static readonly SettingText Height = new("Height", SizeOfMap);

    public static readonly SettingText BlockShare = new(
        "Block share, %",
        "How many of the cells are walls. More walls make more detours. There is always a way to the exit, so a map can get fewer "
        + "walls than set.")
    {
        ShortLabel = "Blocks, %",
    };

    public static readonly SettingText MaxTurns = new(
        "Maximum turns",
        "After this many turns the episode ends as lost. Too few turns make a far exit impossible to reach; many turns make lost "
        + "episodes long.")
    {
        ShortLabel = "Turns",
    };

    public static readonly SettingText HeroSpeed = new(
        "Hero speed",
        "How many steps the hero can make in one turn, before the enemies move. A larger value makes it easier to escape.");

    public static readonly SettingText VisionRadius = new(
        "Vision radius",
        "How far the hero sees, in cells. Walls hide what is behind them. A larger value shows more of the map at once. "
        + $"{SeriesTexts.WholeMap}: it sees the whole map, also behind walls.");

    public static readonly SettingText Brain = new(
        "Brain",
        "Who decides the steps of the hero. Random: every step by chance. Go right: looks for the exit on the right side and "
        + "remembers what it has seen. A trained model: what it has learned.");

    /// <summary>In a form that also has settings of who learns.</summary>
    public static readonly SettingText BrainOfHero = new("Brain of the hero", Brain.Explanation);

    public static readonly SettingText Seed = new(
        "Seed",
        "The start number for everything random. The same seed with the same map settings gives the same maps. Empty: a new number "
        + "is drawn.");

    public static readonly SettingText SeedOfVariants = Seed with
    {
        Explanation = Seed.Explanation + " All variants get the same one. Every episode still has a seed of its own, made from the start "
            + "seed: with the same map settings episode 1, 2, 3... have the same maps in all variants. A later stage can begin with "
            + "another episode number, so its maps can be shifted. The same seed does not promise the same model.",
    };

    // The enemies.
    public static readonly SettingText EnemyWay = new(
        "Enemies: the way",
        "How the number of enemies is calculated. Fixed number: the same on every map. % of cells: this share of all cells. "
        + "Per 10x10, by area: twice the width and height gives four times as many. Per 10x10, by side: twice the width and height "
        + "gives twice as many.")
    {
        RowLabel = "Enemies",
    };

    public static readonly SettingText EnemyValue = new(
        "Enemies: the value",
        "How many enemies there are, in the way chosen next to it. 0: no enemies. More enemies make it harder to reach the exit.")
    {
        ShortLabel = "Enemies",
        RowLabel = "",
    };

    public static readonly SettingText EnemyDistance = new(
        "Min distance to hero at start",
        "No enemy starts closer to the hero than this many cells. It is counted along the longer of the two directions, so a "
        + "diagonal neighbour is 1 away. It counts only at the start; later the enemies can come as close as they want. A larger "
        + "value gives the hero more time, but on a small map there may be room for fewer enemies.");

    public static readonly SettingText EnemySpeed = new(
        "Enemy speed",
        "How many steps every enemy can make in one turn, after the hero has moved. If it is larger than the speed of the hero, "
        + "running away hardly helps.");

    public static readonly SettingText EnemyVisionRadius = new(
        "Enemy vision radius",
        "How far an enemy sees during the game, in cells. Walls hide the hero. If it is smaller than the distance at the start, no "
        + $"enemy sees the hero at first (not with {SeriesTexts.WholeMap}). {SeriesTexts.WholeMap}: enemies see the whole map.");

    public static readonly SettingText EnemyBrain = new(
        "Enemy brain",
        "Who decides the steps of the enemies. Random: every step by chance. Chaser: goes to the hero when it sees it, then to the "
        + "place where it saw it last. A trained model: what it has learned.");

    // New training.
    private const string AutomaticName =
        "It follows the settings until you type your own, and again after the next change of a setting.";

    public static readonly SettingText Name = new("Name", "The name of the training and of its model. " + AutomaticName);

    public static readonly SettingText NameOfVariants = Name with
    {
        Explanation = "The name of the experiment. Its trainings and their models get it too, with the number of the variant at the "
            + "end: v1, v2... " + AutomaticName,
    };

    public static readonly SettingText KeepName = new(
        "Keep my name",
        "On: your name stays when you change settings. Off: every change of a setting sets the automatic name again.")
    {
        ShortLabel = "Keep",
    };

    public static readonly SettingText Learns = new(
        "Who learns",
        "Hero: only the hero learns. Enemies: only the enemies learn, all with one common model. Both in turns: one side learns while "
        + "the other one stays as it is, then they change. Both at once: both learn in the same games.");

    public static readonly SettingText LearningsPerPhase = new(
        "Learnings per phase",
        "Only for Both in turns: how often one side learns before the other one goes on. A small value changes sides often; a large "
        + "one gives a side more time to adapt.");

    public static readonly SettingText ExitReward = new(
        "Plus: reward for the exit",
        "What the hero gets when it reaches the exit. Compared with the minus values it says how much the exit is worth.");

    public static readonly SettingText CaughtPenalty = new(
        "Minus: hero is caught",
        "What the hero loses when it is caught. A stronger minus makes it more careful; too strong, it may only run away.");

    public static readonly SettingText Penalty = new(
        "Minus: no exit, for all steps of the longest episode together",
        "The cost for all steps of the longest episode together, not for one. Every step costs its part, so a quick exit is worth "
        + "more than a slow one. A stronger minus gives more reason to hurry.");

    private const string HitIntoWall =
        "The cost for each hit into a wall, not for the whole episode: a step into a block or over the edge of the map. It comes on top "
        + "of the cost of the step. 0: a hit has no cost of its own. When the hits cost more than reaching the goal brings, the model "
        + "mostly learns not to hit, for example by staying where it is.";

    public static readonly SettingText WallPenalty = new("Minus: for each hit into a wall", HitIntoWall);

    public static readonly SettingText CatchReward = new(
        "Plus: catch, for every enemy",
        "What every enemy gets when any of them catches the hero. It rewards working together.");

    public static readonly SettingText CatchBonus = new(
        "Plus: bonus of the one that catches",
        "What the enemy that catches the hero gets in addition. A larger bonus makes the enemies compete.");

    public static readonly SettingText ExitPenalty = new(
        "Minus: hero reaches the exit",
        "What every enemy loses when the hero reaches the exit.");

    public static readonly SettingText EnemyPenalty = new(
        "Minus: no catch, for all steps of the longest episode together",
        "The cost for all steps of an enemy in the longest episode together, not for one. Every step costs its part, so a quick catch "
        + "is worth more.");

    public static readonly SettingText EnemyWallPenalty = new(
        "Minus: enemy, for each hit into a wall", HitIntoWall + " A step into another enemy or the exit is no hit.");

    private const string SizeOfProposal =
        "The size of the last and largest map. Propose stages fills the table with maps that grow up to this size and replaces what "
        + "is there.";

    public static readonly SettingText SeveralVariants = new(
        "Several variants",
        "Starts several trainings at once that differ only in the settings that you choose with Add setting, one after another in the "
        + "queue. So you can see which value makes the model learn best. Everything else is the same in all of them.");

    public static readonly SettingText VariantCount = new(
        "Number of variants",
        "How many trainings are started. A higher number adds variants at the end with the common values; a lower one takes the last "
        + "ones away.");

    public static readonly SettingText ProposalWidth = new("Width", SizeOfProposal);

    public static readonly SettingText ProposalHeight = new("Height", SizeOfProposal);

    public static readonly SettingText EpisodesPerStage = new(
        "Episodes per stage",
        "Sets the number of episodes of all stages at once. You can change single stages afterwards.");

    // The stages of a new training.
    private const string SizeOfStage =
        "Size of the maps in this stage. Small maps first are easier: the model finds the exit by chance more often.";

    public static readonly SettingText StageWidth = new("Width", SizeOfStage);

    public static readonly SettingText StageHeight = new("Height", SizeOfStage);

    public static readonly SettingText StageEpisodes = new(
        "Episodes",
        "How many episodes are played at least. More episodes give the model more to learn from and take longer.");

    public static readonly SettingText StageMaxTurns = new(
        "Maximum turns",
        "After this many turns an episode ends. It also sets how much one step costs: more turns, smaller cost per step.");

    public static readonly SettingText StageWithEnemies = new(
        "With enemies",
        "Off: this stage is played without enemies, for example to learn the way to the exit first.");

    public static readonly SettingText StageEnemies = new(
        "Enemies",
        "The number of enemies on the map of this stage. It follows from the setting above until you type another one; then it stays. "
        + "Empty the field or click its arrow to get the calculated number again. Where the map has too little room, a game gets fewer.");

    public static readonly SettingText StageLongestEpisode = new(
        "Longest episode, steps",
        "Maximum turns x speed: the most steps one actor can make in an episode.");

    public static readonly SettingText StagePenaltyPerStep = new(
        "Penalty per step",
        "The minus for a whole episode divided by the steps of the longest one.");

    public static readonly SettingText StageStepsPerGame = new(
        "Steps per game in a rollout",
        "How many steps every game plays before the model learns once.");

    public static readonly SettingText StageGames = new(
        "Games at the same time",
        "How many games are played side by side. The model learns from all of them together.");

    // Run and Start series.
    public static readonly SettingText StepsPerSecond = new(
        "Steps per second",
        "How fast the player shows the steps. It changes only what you see, not the game.");

    public static readonly SettingText PauseBetweenTurns = new(
        "Pause between turns, s",
        "How long the player waits after every turn. 0: no pause.");

    public static readonly SettingText AsFastAsPossible = new(
        "As fast as possible",
        "The player shows the steps without waiting. Speed and pause are not used.");

    public static readonly SettingText Episodes = new(
        "Episodes",
        "How many episodes the series plays. More episodes give more reliable figures and take longer.");

    public static readonly SettingText Threads = new(
        "Threads",
        "How many episodes are played at the same time. More threads are faster and use more of the processor; the results stay the "
        + "same.");

    public static readonly SettingText SameSeed = new(
        "Same seed for all",
        "On: all series of this page get the same seed, so with the same map settings they play the same maps and can be compared "
        + "fairly.");

    public static readonly SettingText RecordEpisodes = new(
        "Record episodes",
        "Saves episodes step by step, so that you can watch them later. It needs space in the database.");

    public static readonly SettingText RecordingOutcome = new("Outcome", "Only episodes that end like this are recorded.");

    private const string StepsOfRecording = "Only episodes with this many steps of the hero are recorded. Empty: no limit.";

    public static readonly SettingText RecordingStepsFrom = new("Steps from", StepsOfRecording);

    public static readonly SettingText RecordingStepsTo = new("Steps to", StepsOfRecording);

    private const string PathOfRecording =
        "Only won episodes are recorded whose way was this many times as long as the shortest one. 1: the shortest way; 2: twice as "
        + "long.";

    public static readonly SettingText RecordingPathFrom = new("Path / shortest from", PathOfRecording) { ShortLabel = "Path from" };

    public static readonly SettingText RecordingPathTo = new("Path / shortest to", PathOfRecording) { ShortLabel = "Path to" };

    public static readonly SettingText RecordingMaximum = new(
        "Maximum recordings",
        "At most this many episodes of the series are recorded.");

    public static readonly SettingText RecordMoveProbabilities = new(
        "Record move probabilities",
        "Saves with every step how likely each of the nine actions was for the trained model, so that the player can show it later. "
        + "It works only for actors with a trained model. The recordings need more memory and space in the database.");

    /// <summary>By the name that the trainer reports.</summary>
    private static readonly Dictionary<string, string> LearningParameters = new(StringComparer.Ordinal)
    {
        ["algorithm"] = "The method of learning. PPO improves the model in small, careful steps.",
        ["policy"] = Network,
        ["net_arch"] = Network,
        ["activation_fn"] = Network,
        ["optimizer"] = "The method that changes the weights of the network.",
        ["learning_rate"] = "How strongly one update changes the weights. Larger learns faster, but less steadily.",
        ["batch_size"] = "How many decisions are used for one update of the weights.",
        ["n_epochs"] = "How often the same collected decisions are used in one learning.",
        ["gamma"] = "How much later rewards count. With 0.99 a reward 100 decisions later counts about 37%.",
        ["gae_lambda"] = "How far the real rewards are followed before the estimate of the model is used. Larger: less bias, but more "
            + "noise.",
        ["clip_range"] = "Beyond this change of the probability of an action, one learning gets no further reward for changing it "
            + "more. It is no hard limit. Smaller is usually more careful.",
        ["clip_range_vf"] = "The same for the estimate of the rewards. None: not used.",
        ["normalize_advantage"] = "Whether the advantages of a batch are brought to a common scale. It usually makes learning "
            + "steadier.",
        ["ent_coef"] = "The extra reward for staying random. Larger makes the model try more. 0: none.",
        ["vf_coef"] = "How much the error of the estimate of the rewards counts in an update.",
        ["max_grad_norm"] = "The largest size of the gradient before an update; a larger one is scaled down. It helps against jumps.",
        ["target_kl"] = "A learning stops early when the model has changed by more than about 1.5 times this value (an estimate). "
            + "None: never.",
    };

    private const string Network =
        "The neural network: its kind, the size of its hidden layers, and the function between them.";

    /// <summary>The settings that can vary in an experiment, except the threshold: see <see cref="FindVarying"/>.</summary>
    private static readonly Dictionary<string, SettingText> Varying = new(StringComparer.Ordinal)
    {
        [VaryingSettings.BlockSharePercent] = BlockShare,
        [VaryingSettings.ActorSpeed] = HeroSpeed,
        [VaryingSettings.VisionRadius] = VisionRadius,
        [VaryingSettings.ActorBrain] = BrainOfHero,
        [VaryingSettings.LearningsPerPhase] = LearningsPerPhase,
        [VaryingSettings.ExitReward] = ExitReward,
        [VaryingSettings.CaughtPenalty] = CaughtPenalty,
        [VaryingSettings.Penalty] = Penalty,
        [VaryingSettings.WallPenalty] = WallPenalty,
        [VaryingSettings.EnemyValue] = EnemyValue,
        [VaryingSettings.EnemyDistance] = EnemyDistance,
        [VaryingSettings.EnemySpeed] = EnemySpeed,
        [VaryingSettings.EnemyVisionRadius] = EnemyVisionRadius,
        [VaryingSettings.EnemyBrain] = EnemyBrain,
        [VaryingSettings.EnemyCatchReward] = CatchReward,
        [VaryingSettings.EnemyCatchBonus] = CatchBonus,
        [VaryingSettings.EnemyExitPenalty] = ExitPenalty,
        [VaryingSettings.EnemyPenalty] = EnemyPenalty,
        [VaryingSettings.EnemyWallPenalty] = EnemyWallPenalty,
    };

    /// <summary>For a place that does not know whose success is meant. Elsewhere that follows it, see <see cref="GetThreshold"/>.</summary>
    public const string ThresholdLabel = "Threshold, %";

    /// <param name="label">Says whose success it is.</param>
    /// <param name="latestEpisodes">The most episodes that the success is calculated from.</param>
    public static SettingText GetThreshold(string label, int latestEpisodes) => new(
        label,
        $"How many of the latest episodes (at most {Format.Count(latestEpisodes)}) must be a success for the stage to count as "
        + "reached. After two stages one after another below it the training ends early; stages without enemies in a training with "
        + "enemies do not count for that. It does not change how the model learns.");

    /// <summary>The label and explanation of a setting that varies in an experiment, the same as those of its field.</summary>
    /// <param name="setting">One of <see cref="VaryingSettings"/>.</param>
    /// <returns>
    /// Null for the threshold, whose text depends on the training (<see cref="GetThreshold"/>), and for a setting that is not known.
    /// </returns>
    public static SettingText? FindVarying(string setting) => Varying.GetValueOrDefault(setting);

    /// <summary>The full label of a setting that varies in an experiment. One that is not known keeps the name of the API.</summary>
    /// <param name="setting">One of <see cref="VaryingSettings"/>.</param>
    public static string GetVaryingLabel(string setting) =>
        setting == VaryingSettings.ThresholdPercent ? ThresholdLabel : FindVarying(setting)?.Label ?? setting;

    /// <summary>Null for a parameter that is not known, for example of a later version of the trainer.</summary>
    public static SettingText? FindLearningParameter(string name) =>
        LearningParameters.TryGetValue(name, out var explanation) ? new SettingText(name, explanation) : null;
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The scenarios added for V2.0. The driver they run in, and the older scenarios, are in SimTestDriver.cs.
/// </summary>
public static partial class SimTestDriver
{
    const string k_NewScenarios = "pointer,rush,catch-feel,power-ups,home-flow,settings,problem-screens,audio,layout-tall,layout-short,layout-tablet";

    // Played on a Game view the size of the Realme 7.
    static readonly string[] k_PortraitScenarios = { "portrait", "screens", "human-round", "pointer", "rush", "catch-feel", "power-ups", "home-flow", "settings", "problem-screens", "layout-tall", "layout-short", "layout-tablet" };

    // Played with everything the game has. Every other scenario leaves out what would change a planned round.
    static readonly string[] k_FullGameScenarios = { "human-round", "rush", "catch-feel" };

    [MenuItem("Fruit Drop/Sim/V2.0 scenarios")] static void MenuNew() => RunQueue(k_NewScenarios);

    static IEnumerator<float> NewScenario(string scenario)
    {
        return scenario switch
        {
            "pointer" => Pointer(),
            "rush" => Rush(),
            "catch-feel" => CatchFeel(),
            "power-ups" => PowerUps(),
            "home-flow" => HomeFlow(),
            "settings" => SettingsScreen(),
            "problem-screens" => ProblemScreens(),
            "audio" => Audio(),
            "layout-tall" => Layout("tall"),
            "layout-short" => Layout("short"),
            "layout-tablet" => Layout("tablet"),
            _ => null,
        };
    }

    static void SwitchOffExtras()
    {
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        if (spawner != null)
            spawner.rushEnabled = false;

        var score = Object.FindAnyObjectByType<ScoreManager>();
        if (score != null)
            score.perfectEnabled = false;

        var powerUps = Object.FindAnyObjectByType<PowerUpManager>();
        if (powerUps != null)
            powerUps.dropsEnabled = false;
    }

    static void SetField(object target, string field, object value)
    {
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    static void Capture(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Temp/SimTest-{name}.png"));
    }

    static string Check(bool ok) => ok ? "ok" : "FAIL";

    /// <summary>
    /// V2.0 step 2: the arrow to a fruit that lands out of view. The camera is turned away from a falling red apple
    /// by known angles, and the arrow has to point back the way it came.
    /// </summary>
    static IEnumerator<float> Pointer()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var pointer = Object.FindAnyObjectByType<FruitPointer>();
        ARStatusText.showDebugInEditor = false;
        var start = ScanAndStart(follower, game);
        while (start.MoveNext())
            yield return start.Current;

        // Turning left of the fruit leaves it to the right of the screen, which is -90 degrees from straight up.
        var turns = new (string name, float yaw, float pitch, float expected)[]
        {
            ("turned left of the fruit", -60f, 0f, -90f),
            ("turned right of the fruit", 60f, 0f, 90f),
            ("turned far round, fruit behind", 150f, 0f, 90f),
            ("looking up from it", 0f, -60f, 180f),
        };

        foreach (var turn in turns)
        {
            spawner.StopSpawning();
            spawner.StartSpawning();
            spawner.QueueTypes(Repeat("RedApple", 3));
            float waitStart = Time.time;
            while (spawner.activeFruit.Count == 0 && Time.time - waitStart < 5f)
                yield return 0f;

            if (spawner.activeFruit.Count == 0)
            {
                Log("FAIL: nothing dropped");
                yield break;
            }

            var fruit = spawner.activeFruit[0];
            LookAt(fruit.landingSpot);
            yield return 0.2f;
            bool hiddenInView = pointer.target == null;

            // Turned about the vertical, then tilted, so the expected direction on the screen stays simple.
            var facing = simCamera.eulerAngles;
            simCamera.rotation = Quaternion.Euler(facing.x + turn.pitch, facing.y + turn.yaw, 0f);
            yield return 0.2f;
            float angle = pointer.target != null ? Mathf.DeltaAngle(0f, pointer.angle) : 0f;
            bool ok = hiddenInView && pointer.target == fruit && Mathf.Abs(Mathf.DeltaAngle(angle, turn.expected)) < 15f;
            Log($"{turn.name}: hidden while in view {hiddenInView}, shown {pointer.target == fruit}, points {angle:F0} deg from up (about {turn.expected:F0} expected): {Check(ok)}");
            if (turn.yaw == -60f)
            {
                Capture("pointer");
                yield return 0.2f;
            }

            simCamera.rotation = Quaternion.Euler(facing.x, facing.y, 0f);
            yield return 0.1f;
        }
    }

    /// <summary>
    /// V2.0 step 2: a Fruit Rush. The round clock is set to two seconds before it; the first half is played, the
    /// second half is all misses. Worked by hand: from 45 to 51 s with a drop every 0.45 s makes 14 drops, none of
    /// them rotten, no life lost, and then at least 2.5 s without a drop.
    /// </summary>
    static IEnumerator<float> Rush()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var score = Object.FindAnyObjectByType<ScoreManager>();
        ARStatusText.showDebugInEditor = false;
        var start = ScanAndStart(follower, game);
        while (start.MoveNext())
            yield return start.Current;

        SetField(spawner, "m_RoundTime", 43f);
        SetField(spawner, "m_TimeUntilSpawn", 5f);
        float began = -1f, ended = -1f, firstAfter = -1f;
        int drops = 0, rotten = 0, notBonus = 0, caught = 0, missed = 0;
        void RushChanged(bool on)
        {
            if (on)
                began = spawner.roundTime;
            else
                ended = spawner.roundTime;
        }

        void Spawned(Fruit fruit)
        {
            if (began >= 0f && ended < 0f)
            {
                drops++;
                rotten += fruit.type.isHazard ? 1 : 0;
                notBonus += fruit.isBonus ? 0 : 1;
            }
            else if (ended >= 0f && firstAfter < 0f)
            {
                firstAfter = spawner.roundTime;
            }
        }

        void Landed(Fruit fruit, bool wasCaught)
        {
            if (!fruit.isBonus)
                return;

            if (wasCaught)
                caught++;
            else
                missed++;
        }

        spawner.rushChanged += RushChanged;
        spawner.fruitSpawned += Spawned;
        spawner.fruitLanded += Landed;
        int streakBeforeMisses = 0;
        bool captured = false;
        while (firstAfter < 0f && spawner.roundTime < 60f && game.state == GameStateManager.GameState.Playing)
        {
            var next = NextToLand(spawner, follower, false);
            if (spawner.roundTime < 49f)
            {
                if (next != null)
                    LookAt(next.landingSpot);

                streakBeforeMisses = score.streak;
            }
            else
            {
                simCamera.rotation = Quaternion.Euler(89f, simCamera.eulerAngles.y, 0f);
            }

            if (!captured && spawner.roundTime > 47.5f)
            {
                captured = true;
                Capture("rush");
            }

            yield return 0f;
        }

        spawner.rushChanged -= RushChanged;
        spawner.fruitSpawned -= Spawned;
        spawner.fruitLanded -= Landed;
        Log($"Rush from {began:F2} to {ended:F2} s: {Check(Mathf.Abs(began - 45f) < 0.1f && Mathf.Abs(ended - 51f) < 0.1f)}");
        Log($"{drops} drops (14 expected, fewer if the floor ran out): {Check(drops >= 12 && drops <= 15)}; rotten {rotten}, without the bonus mark {notBonus}: {Check(rotten == 0 && notBonus == 0)}");
        Log($"Caught {caught}, missed {missed}; lives {score.lives}, streak {streakBeforeMisses} before the misses and {score.streak} after: " +
            $"{Check(missed > 0 && caught > 0 && score.lives == 3 && score.streak >= streakBeforeMisses)}");
        Log($"First drop {firstAfter - ended:F2} s after the rush: {Check(firstAfter - ended >= 2.45f)}");
    }

    /// <summary>
    /// Plays fruit after fruit, each with its own aim: the basket's centre this far beside the landing spot, or NaN to
    /// look straight down and let it fall. Calls <paramref name="landed"/> after each one.
    /// </summary>
    static IEnumerator<float> PlayAimed(FruitType[] types, float[] offsets, FloorBasketFollower follower, FruitSpawner spawner, GameStateManager game, Action<int, Fruit, bool> landed)
    {
        spawner.StopSpawning();
        spawner.StartSpawning();
        spawner.QueueTypes(types);
        int index = 0;
        void Landed(Fruit fruit, bool caught)
        {
            if (index < offsets.Length)
                landed(index, fruit, caught);

            index++;
        }

        spawner.fruitLanded += Landed;
        float start = Time.time;

        // Aimed at where each fruit was going to land at first, because the magnet moves the spot.
        Fruit aimedAt = null;
        int aimedIndex = -1;
        var spot = Vector3.zero;
        while (index < offsets.Length && game.state == GameStateManager.GameState.Playing && Time.time - start < 60f)
        {
            var next = NextToLand(spawner, follower, false);
            if (next != null && (next != aimedAt || index != aimedIndex))
            {
                aimedAt = next;
                aimedIndex = index;
                spot = next.landingSpot;
            }

            if (next != null && float.IsNaN(offsets[index]))
                simCamera.rotation = Quaternion.Euler(89f, simCamera.eulerAngles.y, 0f);
            else if (next != null)
                LookAt(spot + Vector3.right * offsets[index]);

            yield return 0f;
        }

        spawner.fruitLanded -= Landed;
        if (index < offsets.Length && game.state == GameStateManager.GameState.Playing)
            Log($"FAIL: only {index} of {offsets.Length} fruit landed");
    }

    /// <summary>
    /// V2.0 step 3: perfect catches, the rising catch sound, the drop into the basket, splats and the screen's edge.
    /// Worked by hand: two perfect red apples (15 each), one caught 9 cm off the centre (10), one missed, one perfect
    /// again: 55 points and 3 perfect. Pitch 1, then 2 and 4 semitones up, and 1 again after the miss.
    /// </summary>
    static IEnumerator<float> CatchFeel()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var score = Object.FindAnyObjectByType<ScoreManager>();
        var audio = Object.FindAnyObjectByType<GameAudio>();
        var splats = Object.FindAnyObjectByType<FloorSplats>();
        var glow = Object.FindAnyObjectByType<ScreenGlow>();
        ARStatusText.showDebugInEditor = false;
        var start = ScanAndStart(follower, game);
        while (start.MoveNext())
            yield return start.Current;

        var pitches = new List<float>();
        var popups = new List<string>();
        var notes = new List<string>();
        audio.played += clip =>
        {
            if (clip.name == "CatchPop")
                pitches.Add(audio.lastCatchPitch);
        };
        Object.FindAnyObjectByType<ScorePopups>().shown += text => popups.Add(text.Replace("\n", " ").Replace("<size=55%>", "").Replace("</size>", ""));
        const float none = float.NaN;
        var play = PlayAimed(new List<FruitType>(Repeat("RedApple", 5)).ToArray(), new[] { 0f, 0f, 0.09f, none, 0f }, follower, spawner, game, (i, fruit, caught) =>
        {
            float at = Time.time;
            if (i == 0)
            {
                ReadAt(at + 0.1f, () => $"  0.1 s after a catch: visible {fruit.gameObject.activeSelf}, scale {fruit.transform.localScale.x:F2}, falling {fruit.isFalling}", notes);
                ReadAt(at + 0.3f, () => $"  0.3 s after: visible {fruit.gameObject.activeSelf}", notes);
                CaptureAt(at + 0.08f, "Temp/SimTest-catch-perfect.png");
            }
            else if (i == 3)
            {
                ReadAt(at + 0.05f, () => $"  just after the miss: splats {splats.visibleCount}, edge of the screen alpha {glow.color.a:F2}, red {glow.color.r:F2}", notes);
                ReadAt(at + 0.8f, () => $"  0.8 s after: splats {splats.visibleCount}, edge alpha {glow.color.a:F2}", notes);
                CaptureAt(at + 0.15f, "Temp/SimTest-catch-miss.png");
            }
        });
        while (play.MoveNext())
            yield return play.Current;

        yield return 0.3f;
        foreach (string note in notes)
            Log(note);

        Log($"Score {score.score} (worked by hand 55), perfect {score.perfectCount} (3), lives {score.lives} (2): {Check(score.score == 55 && score.perfectCount == 3 && score.lives == 2)}");
        Log($"Pop-ups: {string.Join(", ", popups)}");
        Log($"Pitches: {string.Join(", ", pitches.ConvertAll(p => p.ToString("F3")))} (1.000, 1.122, 1.260, 1.000): " +
            Check(pitches.Count == 4 && Mathf.Abs(pitches[0] - 1f) < 0.001f && Mathf.Abs(pitches[1] - 1.1225f) < 0.001f && Mathf.Abs(pitches[2] - 1.2599f) < 0.001f && Mathf.Abs(pitches[3] - 1f) < 0.001f));

        // One life left: the edge pulses slowly between nothing and 0.3.
        play = PlayAimed(new[] { LoadType("RedApple"), LoadType("RottenApple") }, new[] { none, 1f }, follower, spawner, game, (i, fruit, caught) => { });
        bool captured = false;
        float lowest = 1f, highest = 0f, lastLifeSince = -1f;
        while (play.MoveNext())
        {
            if (score.lives == 1 && lastLifeSince < 0f)
                lastLifeSince = Time.time;

            if (lastLifeSince >= 0f && Time.time - lastLifeSince > 0.8f)
            {
                lowest = Mathf.Min(lowest, glow.color.a);
                highest = Mathf.Max(highest, glow.color.a);
            }

            // The crossed-out ring, seen from where the player stands.
            var rotten = spawner.activeFruit.Count > 0 ? spawner.activeFruit[0] : null;
            if (!captured && rotten != null && rotten.type.isHazard && rotten.secondsToLand < 0.8f)
            {
                captured = true;
                LookAt(rotten.landingSpot + Vector3.right * 0.3f);
                Capture("catch-rotten");
            }

            yield return play.Current;
        }

        Log($"On the last life ({score.lives}) the edge went between {lowest:F2} and {highest:F2}: {Check(score.lives == 1 && lowest < 0.05f && highest > 0.25f && highest < 0.31f)}");
    }

    static FruitType LoadPowerUp(PowerUpType powerUp) => LoadType($"PowerUps/{powerUp}");

    /// <summary>
    /// V2.0 step 4: every power-up, first on its own schedule and then one after another in a planned order.
    /// Worked by hand: 10 with the magnet, 2 x 20 with double points, and 10 with the shield make 60 points; the
    /// shield blocks one miss and one rotten catch, the next miss costs a life, and the heart brings it back.
    /// </summary>
    static IEnumerator<float> PowerUps()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var score = Object.FindAnyObjectByType<ScoreManager>();
        var powerUps = Object.FindAnyObjectByType<PowerUpManager>();
        ARStatusText.showDebugInEditor = false;
        var start = ScanAndStart(follower, game);
        while (start.MoveNext())
            yield return start.Current;

        FruitType red = LoadType("RedApple"), rotten = LoadType("RottenApple");
        const float none = float.NaN;
        var results = new List<string>();
        void Note(int i, Fruit fruit, bool caught) => results.Add($"{fruit.type.displayName} {(caught ? "caught" : "missed")}");

        // 1. The schedule: the first one is due 20 s into the round. One let go costs nothing and the next is 18-28 s on.
        float due = powerUps.timeUntilDrop + spawner.playTime;
        Log($"First power-up due {due:F1} s into the round: {Check(Mathf.Abs(due - 20f) < 0.2f)}");
        Fruit dropped = null;
        void Spawned(Fruit fruit) => dropped = fruit.type.isPowerUp ? fruit : dropped;
        spawner.fruitSpawned += Spawned;
        spawner.StopSpawning();
        spawner.StartSpawning();
        SetField(spawner, "m_TimeUntilSpawn", 1f);
        SetField(powerUps, "m_TimeUntilDrop", 0.2f);
        powerUps.dropsEnabled = true;
        float waitStart = Time.time;
        while (dropped == null && Time.time - waitStart < 4f)
            yield return 0f;

        powerUps.dropsEnabled = false;
        spawner.fruitSpawned -= Spawned;
        SetField(spawner, "m_TimeUntilSpawn", 30f);
        if (dropped == null)
        {
            Log("FAIL: no power-up dropped");
            yield break;
        }

        Log($"Dropped a {dropped.type.displayName}, the next in {powerUps.timeUntilDrop:F1} s: {Check(powerUps.timeUntilDrop > 17.8f && powerUps.timeUntilDrop <= 28f && dropped.type.powerUp != PowerUpType.ExtraHeart)}");
        simCamera.rotation = Quaternion.Euler(89f, simCamera.eulerAngles.y, 0f);
        while (dropped.isFalling)
            yield return 0f;

        Log($"Let go: lives {score.lives}, score {score.score}, missed count {spawner.missedCount}: {Check(score.lives == 3 && score.score == 0 && spawner.missedCount == 0)}");

        // 2. What each looks like on the way down.
        foreach (var type in powerUps.types)
        {
            spawner.StopSpawning();
            spawner.StartSpawning();
            spawner.QueueTypes(new[] { type });
            while (spawner.activeFruit.Count == 0)
                yield return 0f;

            var bubble = spawner.activeFruit[0];
            while (bubble.secondsToLand > 0.4f)
            {
                LookAt(bubble.landingSpot + Vector3.right * 0.3f);
                yield return 0f;
            }

            Capture($"power-{type.powerUp}");
            yield return 0.1f;
        }

        // 3. Magnet: fruit landing 0.35 m beside the basket comes in, rotten fruit does not.
        var play = PlayAimed(new[] { LoadPowerUp(PowerUpType.Magnet), red, rotten }, new[] { 0f, 0.35f, 0.35f }, follower, spawner, game, Note);
        bool captured = false;
        while (play.MoveNext())
        {
            if (!captured && powerUps.IsActive(PowerUpType.Magnet) && spawner.activeFruit.Count > 0 && spawner.activeFruit[0].secondsToLand < 0.6f)
            {
                captured = true;
                Capture("power-magnet-on");
            }

            yield return play.Current;
        }

        Log($"Magnet: {string.Join(", ", results)}; {powerUps.Remaining(PowerUpType.Magnet):F1} s left; score {score.score}: " +
            Check(results.Count == 3 && results[1].EndsWith("caught") && results[2].EndsWith("missed") && score.score == 10));
        results.Clear();

        // 4. Double points.
        play = PlayAimed(new[] { LoadPowerUp(PowerUpType.DoublePoints), red, red }, new[] { 0f, 0f, 0f }, follower, spawner, game, Note);
        while (play.MoveNext())
            yield return play.Current;

        Log($"Double points: {string.Join(", ", results)}; score {score.score} (50): {Check(score.score == 50)}");
        results.Clear();

        // 5. Shield: waits for a mistake, blocks a miss, keeps the streak. A second one blocks a rotten catch.
        // Nothing falls while the double points run out.
        spawner.StopSpawning();
        spawner.StartSpawning();
        SetField(spawner, "m_TimeUntilSpawn", 30f);
        while (powerUps.IsActive(PowerUpType.DoublePoints))
            yield return 0f;

        bool shieldAfterMiss = true, shieldBeforeMiss = false;
        int streakAfterMiss = 0;
        play = PlayAimed(new[] { LoadPowerUp(PowerUpType.Shield), red, red, LoadPowerUp(PowerUpType.Shield), rotten, red }, new[] { 0f, none, 0f, 0f, 0f, none }, follower, spawner, game, (i, fruit, caught) =>
        {
            Note(i, fruit, caught);
            if (i == 0)
                shieldBeforeMiss = true;

            if (i == 1)
            {
                shieldAfterMiss = score.hasShield;
                streakAfterMiss = score.streak;
                CaptureAt(Time.time + 0.1f, "Temp/SimTest-power-blocked.png");
            }

            if (i == 4)
                results.Add($"(lives {score.lives}, score {score.score}, streak {score.streak})");
        });
        captured = false;
        while (play.MoveNext())
        {
            if (!captured && score.hasShield && results.Count == 4)
            {
                captured = true;
                CaptureAt(Time.time + 0.5f, "Temp/SimTest-power-shield-on.png");
            }

            yield return play.Current;
        }

        Log($"Shield: {string.Join(", ", results)}; after the first miss streak {streakAfterMiss} (3), shield {shieldAfterMiss}; at the end lives {score.lives} (2), score {score.score} (60): " +
            Check(shieldBeforeMiss && !shieldAfterMiss && streakAfterMiss == 3 && score.lives == 2 && score.score == 60 && score.streak == 0));
        results.Clear();

        // 6. The extra heart gives the life back, and a second one does nothing.
        play = PlayAimed(new[] { LoadPowerUp(PowerUpType.ExtraHeart), LoadPowerUp(PowerUpType.ExtraHeart) }, new[] { 0f, 0f }, follower, spawner, game, (i, fruit, caught) => results.Add($"{score.lives}"));
        while (play.MoveNext())
            yield return play.Current;

        // Read at the landing, before or after the manager hears of it, so only the end counts.
        Log($"Extra heart twice: lives {score.lives} (3): {Check(score.lives == 3)}");
        results.Clear();

        // 7. Slow time: half the speed, the clock of the difficulty too, and a pause uses none of it up.
        play = PlayAimed(new[] { LoadPowerUp(PowerUpType.SlowTime), red, red, red, red, red }, new[] { 0f, 0f, 0f, 0f, 0f, 0f }, follower, spawner, game, Note);
        float slowStarted = -1f, slowEnded = -1f, slowSpeed = 0f, paused = 0f, fullSpeed = 0f, roundAtStart = 0f, roundDuring = 0f, playAtStart = 0f, playDuring = 0f;
        while (play.MoveNext())
        {
            bool slow = powerUps.IsActive(PowerUpType.SlowTime);
            if (slow && slowStarted < 0f)
            {
                slowStarted = Time.time;
                roundAtStart = spawner.roundTime;
                playAtStart = spawner.playTime;
            }

            var falling = spawner.activeFruit.Count > 0 ? spawner.activeFruit[0] : null;
            if (slow && falling != null && slowSpeed == 0f)
            {
                // Measured from how it moves, not from what it says.
                float height = falling.transform.position.y, at = Time.time;
                yield return 0.25f;
                slowSpeed = (height - falling.transform.position.y) / (Time.time - at);
                Capture("power-slow-on");
                float left = powerUps.Remaining(PowerUpType.SlowTime);
                game.PauseByPlayer();
                float pauseStart = Time.time;
                yield return 2f;
                float leftAfter = powerUps.Remaining(PowerUpType.SlowTime);
                game.ResumeByPlayer();
                while (game.state != GameStateManager.GameState.Playing)
                    yield return 0f;

                paused = Time.time - pauseStart;
                Log($"Paused with {left:F2} s of slow time left, {leftAfter:F2} s after 2 s: {Check(Mathf.Abs(left - leftAfter) < 0.05f)}");
            }

            if (slow)
            {
                roundDuring = spawner.roundTime - roundAtStart;
                playDuring = spawner.playTime - playAtStart;
            }
            else if (slowStarted >= 0f && slowEnded < 0f)
            {
                slowEnded = Time.time;
            }

            if (slowEnded >= 0f && falling != null && fullSpeed == 0f)
                fullSpeed = falling.speed;

            yield return play.Current;
        }

        Log($"Slow time: lasted {slowEnded - slowStarted - paused:F2} s of play (6), fruit at {slowSpeed:F2} m/s then {fullSpeed:F2} m/s, round clock moved {roundDuring:F2} s in {playDuring:F2} s: " +
            Check(Mathf.Abs(slowEnded - slowStarted - paused - 6f) < 0.15f && Mathf.Abs(slowSpeed / fullSpeed - 0.5f) < 0.06f && Mathf.Abs(roundDuring / playDuring - 0.5f) < 0.02f));
        Log($"Fruit: {string.Join(", ", results)}");
    }

    static IEnumerator<float> PressBack()
    {
        QueueEscape(true);
        yield return 0.1f;
        QueueEscape(false);
        yield return 0.3f;
    }

    // Presses a button the way a finger would: only if a tap on it would reach it.
    static bool Tap(string name)
    {
        var button = FindButton(name);
        if (button == null || !button.isActiveAndEnabled || !CanTap(button))
        {
            Log($"FAIL: a tap on {name} does not reach it");
            return false;
        }

        button.onClick.Invoke();
        return true;
    }

    /// <summary>
    /// V2.0 step 6: every way through the screens. Scanning guide, How to play from home, Play, pause, home with its
    /// question, Game Over and home from there, and the back key on each.
    /// </summary>
    static IEnumerator<float> HomeFlow()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var home = Object.FindAnyObjectByType<StartScreen>();
        var help = Object.FindAnyObjectByType<HowToPlayPanel>();
        var pause = Object.FindAnyObjectByType<PauseMenu>();
        var over = Object.FindAnyObjectByType<GameOverScreen>();
        ARStatusText.showDebugInEditor = false;
        yield return 0.5f;
        Log($"Scanning: home shown {home.isShowing}, guide \"{HudText("Guide Text")}\", progress {home.scanProgress:F2}, Play shown {FindActive("Start Button")}: " +
            Check(home.isShowing && FindActive("Scan Guide") && !FindActive("Start Button")));
        Capture("home-scanning");
        float before = home.scanProgress;
        var wait = WaitForPlaneFloor(follower);
        while (wait.MoveNext())
            yield return wait.Current;

        float highest = 0f;
        var scan = ScanRoom(10f);
        while (scan.MoveNext())
        {
            highest = Mathf.Max(highest, home.scanProgress);
            yield return scan.Current;
        }

        float readyWait = Time.time;
        while (game.state != GameStateManager.GameState.Ready && Time.time - readyWait < 10f)
            yield return 0.25f;

        LookAt(follower.basket.transform.position);
        yield return 1f;
        Log($"Progress went from {before:F2} to {highest:F2}; {game.state}, Play shown {FindActive("Start Button")}: {Check(highest > before && FindActive("Start Button") && !FindActive("Scan Guide"))}");
        Capture("home-ready");
        yield return 0.3f;

        // How to play, every page.
        Tap("How To Button");
        for (int i = 0; i < help.pageCount; i++)
        {
            yield return 0.8f;
            Capture($"howto-{i + 1}");
            yield return 0.2f;
            if (i < help.pageCount - 1)
                Tap("Next Button");
        }

        Log($"How to play: page {help.page + 1} of {help.pageCount}, back pages {BackStack.count}: {Check(help.isShowing && help.page == 3 && BackStack.count == 1)}");
        Tap("Got It Button");
        yield return 0.3f;
        Tap("How To Button");
        yield return 0.3f;
        var back = PressBack();
        while (back.MoveNext())
            yield return back.Current;

        Log($"Opened again and closed with back: shown {help.isShowing}, still {game.state}: {Check(!help.isShowing && game.state == GameStateManager.GameState.Ready)}");

        // A round, paused; back answers the question with no; then home.
        Tap("Start Button");
        var countdown = WaitForPlaying(game);
        while (countdown.MoveNext())
            yield return countdown.Current;

        Log($"Play: {game.state}, home shown {home.isShowing}: {Check(game.state == GameStateManager.GameState.Playing && !home.isShowing)}");
        yield return 1f;
        Tap("Pause Button");
        yield return 0.5f;
        Capture("pause");
        yield return 0.2f;
        Tap("Home Button Pause");
        yield return 0.5f;
        bool asked = pause.isAsking;
        Capture("confirm");
        yield return 0.2f;
        back = PressBack();
        while (back.MoveNext())
            yield return back.Current;

        Log($"Home from the pause menu asks {asked}; back closes only the question: {Check(asked && !pause.isAsking && pause.isShowing && game.isPausedByPlayer)}");
        Tap("Home Button Pause");
        yield return 0.3f;
        Tap("Confirm Yes Button");
        yield return 0.6f;
        Log($"Yes: {game.state}, home shown {home.isShowing}, menu {pause.isShowing}, fruit left {spawner.activeFruit.Count}, held {spawner.isPaused}: " +
            Check(game.state == GameStateManager.GameState.Ready && home.isShowing && !pause.isShowing && spawner.activeFruit.Count == 0 && !spawner.isPaused));

        // A round to its end, and home from there with the button, then once more with back.
        for (int i = 0; i < 2; i++)
        {
            Tap("Start Button");
            countdown = WaitForPlaying(game);
            while (countdown.MoveNext())
                yield return countdown.Current;

            simCamera.rotation = Quaternion.Euler(89f, simCamera.eulerAngles.y, 0f);
            float start = Time.time;
            while (game.state == GameStateManager.GameState.Playing && Time.time - start < 40f)
                yield return 0.1f;

            yield return 2.5f;
            bool shown = over.isShowing;
            LookAt(follower.basket.transform.position);
            if (i == 0)
            {
                Capture("gameover-nothing");
                yield return 0.2f;
                Tap("Home Button");
            }
            else
            {
                back = PressBack();
                while (back.MoveNext())
                    yield return back.Current;
            }

            yield return 0.8f;
            Log($"Game Over shown {shown}, home with {(i == 0 ? "the button" : "back")}: {game.state}, home shown {home.isShowing}: {Check(shown && !over.isShowing && home.isShowing && game.state == GameStateManager.GameState.Ready)}");
        }
    }

    /// <summary>
    /// V2.0 step 6: the settings from the home screen. Each switch changes its setting and no other.
    /// </summary>
    static IEnumerator<float> SettingsScreen()
    {
        var panel = Object.FindAnyObjectByType<SettingsPanel>();
        ARStatusText.showDebugInEditor = false;
        bool music = GameSettings.musicOn, sound = GameSettings.soundOn, vibration = GameSettings.vibrationOn;
        GameSettings.musicOn = GameSettings.soundOn = GameSettings.vibrationOn = true;
        yield return 0.5f;
        Tap("Settings Button");
        yield return 0.5f;
        Capture("settings-on");
        yield return 0.2f;
        string State() => $"{HudText("Music State")}/{HudText("Sound State")}/{HudText("Vibration State")} {GameSettings.musicOn}/{GameSettings.soundOn}/{GameSettings.vibrationOn}";
        Log($"Open: {State()}: {Check(State() == "On/On/On True/True/True")}");
        Tap("Music Button");
        yield return 0.3f;
        Log($"Music tapped: {State()}, listener volume {AudioListener.volume:F0}: {Check(State() == "Off/On/On False/True/True" && AudioListener.volume == 1f)}");
        Tap("Vibration Button");
        yield return 0.3f;
        Log($"Vibration tapped: {State()}: {Check(State() == "Off/On/Off False/True/False")}");
        Tap("Sound Button");
        yield return 0.3f;
        Log($"Sound tapped: {State()}, listener volume {AudioListener.volume:F0}: {Check(State() == "Off/Off/Off False/False/False" && AudioListener.volume == 0f)}");
        Capture("settings-off");
        yield return 0.2f;
        Tap("Settings Done Button");
        yield return 0.2f;
        Log($"Done: shown {panel.isShowing}, for back to close {BackStack.count}: {Check(!panel.isShowing && BackStack.count == 0)}");
        GameSettings.musicOn = music;
        GameSettings.soundOn = sound;
        GameSettings.vibrationOn = vibration;
    }

    /// <summary>
    /// V2.0 step 6: the screens for a phone that cannot play yet, which the simulation can only pretend to be.
    /// </summary>
    static IEnumerator<float> ProblemScreens()
    {
        var screen = Object.FindAnyObjectByType<ProblemScreen>();
        ARStatusText.showDebugInEditor = false;
        yield return 2.5f;
        Log($"Nothing wrong: {screen.shown}: {Check(screen.shown == ProblemScreen.Problem.None)}");
        foreach (ProblemScreen.Problem problem in Enum.GetValues(typeof(ProblemScreen.Problem)))
        {
            if (problem == ProblemScreen.Problem.None)
                continue;

            screen.simulated = problem;
            yield return 0.5f;
            Capture($"problem-{problem}");
            yield return 0.2f;
            bool hasButton = FindActive("Problem Button");
            bool coversHome = !CanTap(FindButton("Settings Button"));
            Log($"{problem}: \"{HudText("Problem Title")}\", button {(hasButton ? $"\"{HudText("Problem Label")}\", a tap reaches it {CanTap(FindButton("Problem Button"))}" : "none")}, covers the home screen {coversHome}: " +
                Check(screen.shown == problem && coversHome && hasButton == (problem != ProblemScreen.Problem.ArNotSupported)));
        }

        screen.simulated = ProblemScreen.Problem.None;
        yield return 0.3f;
        Log($"Solved: {screen.shown}, a tap on Settings reaches it {CanTap(FindButton("Settings Button"))}: {Check(screen.shown == ProblemScreen.Problem.None && CanTap(FindButton("Settings Button")))}");
    }

    /// <summary>
    /// V2.0 step 7: the music's layers on the home screen, in a round, in a pause and switched off, and the right
    /// sound for each thing that happens. What it sounds like is for ears; this checks that it plays when it should.
    /// </summary>
    static IEnumerator<float> Audio()
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var audio = Object.FindAnyObjectByType<GameAudio>();
        var music = Object.FindAnyObjectByType<GameMusic>();
        var powerUps = Object.FindAnyObjectByType<PowerUpManager>();
        bool musicWasOn = GameSettings.musicOn;
        GameSettings.musicOn = GameSettings.soundOn = true;
        var heard = new List<string>();
        audio.played += clip => heard.Add(clip.name);
        string Take()
        {
            string all = string.Join(", ", heard.FindAll(name => name != "SpawnCue"));
            heard.Clear();
            return all;
        }

        yield return 2f;
        Log($"Home: running {music.isRunning}, calm {music.calmVolume:F2}, beat {music.beatVolume:F2}, apart {music.drift} samples: {Check(music.isRunning && music.calmVolume > 0.39f && music.beatVolume == 0f && music.drift == 0)}");
        Tap("Settings Button");
        yield return 0.4f;
        Tap("Settings Done Button");
        yield return 0.1f;
        string got = Take();
        Log($"Two buttons: {got}: {Check(got == "ButtonTap, ButtonTap")}");
        var start = ScanAndStart(follower, game);
        while (start.MoveNext())
            yield return start.Current;

        yield return 0.2f;
        got = Take();
        Log($"Countdown: {got}: {Check(got.EndsWith("CountBeep, CountBeep, CountBeep, CountGo"))}");
        yield return 1f;
        Log($"Round: calm {music.calmVolume:F2}, beat {music.beatVolume:F2}, apart {music.drift} samples: {Check(music.beatVolume > 0.39f && music.drift == 0)}");

        // Five catches, the last of which raises the multiplier; a shield, which blocks a miss; then slow time to its end.
        var types = new List<FruitType>(Repeat("RedApple", 5)) { LoadPowerUp(PowerUpType.Shield), LoadType("RedApple"), LoadPowerUp(PowerUpType.SlowTime) };
        var play = PlayAimed(types.ToArray(), new[] { 0f, 0f, 0f, 0f, 0f, 0f, float.NaN, 0f }, follower, spawner, game, (i, fruit, caught) => { });
        heard.Clear();
        while (play.MoveNext())
            yield return play.Current;

        spawner.StopSpawning();
        spawner.StartSpawning();
        SetField(spawner, "m_TimeUntilSpawn", 30f);
        yield return 1f;
        got = Take();
        const string expected = "CatchPop, CatchPop, CatchPop, CatchPop, CatchPop, ComboUp, PowerUp, ShieldBlock, MissThud, PowerUp";
        var sorted = new List<string>(got.Split(", "));
        var wanted = new List<string>(expected.Split(", "));
        sorted.Sort();
        wanted.Sort();
        Log($"Catches and power-ups: {got}: {Check(string.Join(",", sorted) == string.Join(",", wanted))}");
        while (powerUps.IsActive(PowerUpType.SlowTime))
            yield return 0f;

        yield return 0.2f;
        got = Take();
        Log($"Slow time over: {got}: {Check(got == "PowerUpEnd")}");

        SetField(spawner, "m_RoundTime", 44.9f);
        spawner.rushEnabled = true;
        yield return 0.5f;
        spawner.rushEnabled = false;
        got = Take();
        Log($"Fruit Rush: {got}: {Check(got == "RushStart")}");

        Tap("Pause Button");
        yield return 1.2f;
        Log($"Paused: calm {music.calmVolume:F2}, beat {music.beatVolume:F2}: {Check(Mathf.Abs(music.calmVolume - 0.16f) < 0.01f && music.beatVolume == 0f)}");
        GameSettings.musicOn = false;
        yield return 1.2f;
        Log($"Music off: running {music.isRunning}, listener volume {AudioListener.volume:F0}: {Check(!music.isRunning && AudioListener.volume == 1f)}");
        GameSettings.musicOn = true;
        yield return 1.2f;
        Log($"Music on again: running {music.isRunning}, calm {music.calmVolume:F2}, apart {music.drift} samples: {Check(music.isRunning && music.drift == 0)}");
        GameSettings.musicOn = musicWasOn;
    }

    // Every text on screen fits its box, every button is inside the screen and big enough for a finger, and no two
    // buttons that can be pressed overlap.
    static void CheckScreen(string shape, string screen)
    {
        var problems = new List<string>();
        int texts = 0;
        foreach (var text in Object.FindObjectsByType<TMPro.TextMeshProUGUI>())
        {
            if (text.text.Length == 0 || !text.isActiveAndEnabled)
                continue;

            texts++;
            var needed = text.GetRenderedValues(true);
            var box = text.rectTransform.rect.size;
            if (needed.x > box.x + 2f || needed.y > box.y + 2f || text.isTextOverflowing)
                problems.Add($"{text.name} needs {needed.x:F0}x{needed.y:F0}, has {box.x:F0}x{box.y:F0}");
        }

        var buttons = new List<(string name, Rect rect)>();
        float dpi = Screen.height / 6.5f;
        foreach (var button in Object.FindObjectsByType<UnityEngine.UI.Button>())
        {
            if (!button.isActiveAndEnabled || !CanTap(button))
                continue;

            var rect = ScreenRect((RectTransform)button.transform);
            if (rect.xMin < 0f || rect.yMin < 0f || rect.xMax > Screen.width || rect.yMax > Screen.height)
                problems.Add($"{button.name} is partly off the screen");

            // 7 mm, on a screen that is 6.5 inches high.
            if (Mathf.Min(rect.width, rect.height) < dpi * 7f / 25.4f)
                problems.Add($"{button.name} is only {Mathf.Min(rect.width, rect.height) / dpi * 25.4f:F1} mm");

            foreach (var other in buttons)
            {
                if (rect.Overlaps(other.rect))
                    problems.Add($"{button.name} overlaps {other.name}");
            }

            buttons.Add((button.name, rect));
        }

        Capture($"layout-{shape}-{screen}");
        Log($"{screen}: {texts} texts, {buttons.Count} buttons: {(problems.Count == 0 ? "ok" : "FAIL: " + string.Join("; ", problems))}");
    }

    /// <summary>
    /// V2.0 step 8: every screen on a tall phone, a short phone and a tablet.
    /// </summary>
    static IEnumerator<float> Layout(string shape)
    {
        var follower = Object.FindAnyObjectByType<FloorBasketFollower>();
        var game = Object.FindAnyObjectByType<GameStateManager>();
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        var score = Object.FindAnyObjectByType<ScoreManager>();
        var powerUps = Object.FindAnyObjectByType<PowerUpManager>();
        var help = Object.FindAnyObjectByType<HowToPlayPanel>();
        var problem = Object.FindAnyObjectByType<ProblemScreen>();
        ARStatusText.showDebugInEditor = false;
        yield return 0.6f;
        Log($"Game view {Screen.width}x{Screen.height}");
        CheckScreen(shape, "scanning");
        yield return 0.2f;
        foreach (ProblemScreen.Problem kind in Enum.GetValues(typeof(ProblemScreen.Problem)))
        {
            problem.simulated = kind;
            yield return 0.5f;
            if (kind != ProblemScreen.Problem.None)
                CheckScreen(shape, kind.ToString());

            yield return 0.2f;
        }

        problem.simulated = ProblemScreen.Problem.None;
        var wait = WaitForPlaneFloor(follower);
        while (wait.MoveNext())
            yield return wait.Current;

        var scan = ScanRoom(10f);
        while (scan.MoveNext())
            yield return scan.Current;

        yield return 1.5f;
        CheckScreen(shape, "home");
        yield return 0.2f;
        Tap("Settings Button");
        yield return 0.5f;
        CheckScreen(shape, "settings");
        yield return 0.2f;
        Tap("Settings Done Button");
        yield return 0.2f;
        Tap("How To Button");
        for (int i = 0; i < help.pageCount; i++)
        {
            yield return 0.5f;
            CheckScreen(shape, $"howto-{i + 1}");
            yield return 0.2f;
            Tap(i < help.pageCount - 1 ? "Next Button" : "Got It Button");
        }

        yield return 0.2f;
        Tap("Start Button");
        yield return 0.5f;
        CheckScreen(shape, "countdown");
        var countdown = WaitForPlaying(game);
        while (countdown.MoveNext())
            yield return countdown.Current;

        // As full as the HUD gets: a score of six figures, every power-up at work and the highest multiplier.
        SetField(spawner, "m_TimeUntilSpawn", 30f);
        SetField(score, "m_Streak", 24);
        for (int i = 0; i < 3; i++)
            score.Apply(LoadType("GoldenApple"), true);

        SetField(score, "m_Score", 123456);
        score.Apply(LoadType("RedApple"), true);
        foreach (var type in powerUps.types)
            powerUps.Activate(type);

        yield return 1.5f;
        CheckScreen(shape, "round");
        yield return 0.2f;
        Tap("Pause Button");
        yield return 0.5f;
        CheckScreen(shape, "pause");
        yield return 0.2f;
        Tap("Home Button Pause");
        yield return 0.5f;
        CheckScreen(shape, "confirm");
        yield return 0.2f;
        Tap("Confirm No Button");
        yield return 0.2f;
        Tap("Resume Button");
        countdown = WaitForPlaying(game);
        while (countdown.MoveNext())
            yield return countdown.Current;

        foreach (string name in new[] { "GreenApple", "Orange", "Lemon", "RedApple" })
            score.Apply(LoadType(name), true);

        for (int i = 0; i < 4; i++)
            score.Apply(LoadType("RedApple"), false);

        yield return 3f;
        CheckScreen(shape, "gameover");
        yield return 0.3f;
        PlayerPrefs.DeleteKey("FruitDropAR.HighScore");
    }
}

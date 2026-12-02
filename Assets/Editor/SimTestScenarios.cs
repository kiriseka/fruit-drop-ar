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
    const string k_NewScenarios = "pointer,rush";

    // Played on a Game view the size of the Realme 7.
    static readonly string[] k_PortraitScenarios = { "portrait", "screens", "human-round", "pointer", "rush" };

    // Played with everything the game has. Every other scenario leaves out what would change a planned round.
    static readonly string[] k_FullGameScenarios = { "human-round", "rush" };

    [MenuItem("Fruit Drop/Sim/V2.0 scenarios")] static void MenuNew() => RunQueue(k_NewScenarios);

    static IEnumerator<float> NewScenario(string scenario)
    {
        return scenario switch
        {
            "pointer" => Pointer(),
            "rush" => Rush(),
            _ => null,
        };
    }

    static void SwitchOffExtras()
    {
        var spawner = Object.FindAnyObjectByType<FruitSpawner>();
        if (spawner != null)
            spawner.rushEnabled = false;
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
}

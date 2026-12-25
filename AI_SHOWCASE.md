# Reflex Age: finishing a booth game with JetBrains Rider and Air

Reflex Age is a one-minute reflex game for an esports booth, made with Unity and C#. This page shows how I used JetBrains tools on it:
what the agent was asked to do, what changed, how it was checked, and what the tools did not do. Every change links to its commit.

## In short

- **JetBrains Rider** (2026.2) has been the project's IDE since 2026-12-04, and Unity's external script editor.
- **JetBrains Air**, bundled in Rider, ran **Claude Code** as the agent. Every code change after v0.2.0 was made this way.
- **Junie** was not used.
- The game was not built in Rider from the start. Everything up to v0.2.0 (the five tests, the UI, the bot players) was written with
  Claude Code in a terminal, without a JetBrains tool. Rider and Air were used to finish the game: two bugs, a new sound set and the README.

| Commit | Made in Air inside Rider | Size | Release |
|---|---|---|---|
| [`ddb39e6`](https://github.com/khj1222/reflex-age/commit/ddb39e6) | A player who walks away no longer blocks the booth | Reflex.cs +33/−5 | v0.3.0 |
| [`c75e343`](https://github.com/khj1222/reflex-age/commit/c75e343) | Rider project files and Rider's Unity package, 3.1.0 → 3.1.1 | settings only | v0.3.0 |
| [`2d10b6c`](https://github.com/khj1222/reflex-age/commit/2d10b6c) | README brought in line with the code | README +14/−2 | – |
| [`dd25ab4`](https://github.com/khj1222/reflex-age/commit/dd25ab4) | The game makes sound for the first time | Reflex.cs +1 | v0.3.1 |
| [`fa41674`](https://github.com/khj1222/reflex-age/commit/fa41674) | Softer sound effects, broken "mistake" sound fixed | Sfx.cs +13/−4 | v0.3.1 |
| [`bb244ab`](https://github.com/khj1222/reflex-age/commit/bb244ab) | README wording matched to the v0.3.1 code | README +11/−9 | – |

The Air sessions for the first two commits and for `dd25ab4` are in the demo video, from 1:23 to 2:17: https://youtu.be/lcaua8lKx-M

## The workflow

1. **One prompt, one problem.** The two prompts quoted below name the problem and say what must stay the same.
2. **The agent edits in Air.** Its diff is shown in Air, inside Rider.
3. **Review.** I reviewed the diffs in Air: the first two (`ddb39e6`, `c75e343`) before the commit. The next three prompts also asked for the
   commit, so the agent committed within seconds of its edit and I read those diffs afterwards. The last README fix (`bb244ab`) used two
   prompts: one to show the diff, one to commit.
4. **The agent commits**, with one topic per commit.
5. **Check outside the IDE.** Claude Code, outside Rider, builds the game without a window and runs bot players: simulated players of three
   skill levels who play full runs at 30× speed. If a fix changes the balance by accident, their scores move.

I did not write the prompts myself. Claude Code, outside Rider, prepared them, and I pasted them into Air.

## Session 1: the player who walks away (2026-12-04)

**Problem.** Two of the five tests, FLICK and SPOT IT, waited forever for a click. If a player left in the middle, the booth was stuck.

**Prompt**, as it appears in Air:

> In this Unity project (Assets/Scripts/Reflex.cs), fix a booth bug: FlickTest ("FLICK") and SpotTest ("SPOT IT") wait forever for a click,
> so a player who walks away mid-test leaves the booth stuck. 1) Give both tests a hard time cap of about 15 s; targets or tiles not hit by
> then count as misses, and the test ends normally. 2) If there is no mouse click for about 20 s during a run, return to the title screen
> without saving a result. Keep the scoring and balance otherwise unchanged. Don't build or launch the game; just make the code change, then
> summarize the diff and explain how to verify it with the existing -autoplay bot mode.

**What changed.** The agent added both limits. It also handled a detail the prompt did not mention: with the old formula, a FLICK player who
hit nothing would have scored near the top. Now each target left unhit also costs the time that scores zero, so hitting nothing scores 0.

**What the agent could not check.** Its summary said so: "the bot always clicks, so it can never
trigger the idle return. Check that by hand: launch without -autoplay, start a run, and walk away."

**How it was checked.**
- Eight bot runs per skill level gave the same scores and run times as before the change.
- A temporary build that skipped clicks, reverted afterwards, showed both time caps and the idle return working.
- Later I recorded a real run with my hand off the mouse. The title screen came back by itself. That clip is in the video.

A later prompt in the same session committed the Rider project files and the package update. Before committing, the agent looked through them and reported "no
secrets, no absolute paths".

## Session 2: a README that matches the code (2026-12-06)

One prompt asked for new booth timings, the walk-away handling, the v0.3.0 bot results and a "How it was made" section. The agent checked
each claim against `Reflex.cs` before committing. One correction: the old text said the game returns to the title "after 8 s, or when idle".
The new text gives the real rules: 8 s after a score is saved, and 40 s before an unsigned result saves itself.

## Session 3: the bug the bots could not hear (2026-12-13)

**Problem.** While testing the screen recording, I noticed that the game made no sound. It never had. Bots run with sound off, so hundreds of
bot runs had passed without a warning. Claude Code, outside Rider, found the cause: the camera is created in code, and nothing added the
`AudioListener` that Unity needs to play audio.

**Prompt**, as it appears in Air:

> In Assets/Scripts/Reflex.cs the camera is created in code (around line 567: `var cam = new GameObject("Camera").AddComponent<Camera>();`),
> but there is no AudioListener anywhere in the project, so Unity never plays any of the Sfx sounds.
> 1. Create a branch `fix/audio-listener` from main.
> 2. Right after that camera line, add: `cam.gameObject.AddComponent<AudioListener>(); // without a listener Unity plays no sound`
> 3. Change nothing else. Show me the diff.
> 4. Commit with the message: "Add AudioListener: sound effects were never audible"
>    Do not push.

**What changed.** One line. The agent first searched the whole project to confirm that no listener existed. It also said: "I haven't run it
in Unity, so the sounds actually playing hasn't been checked yet." I then heard the sound on a test build.

**Then the sounds themselves.** Now that I could hear them, I found them unpleasant. A Claude review of the generated waveforms found two
causes: the hit sound was mostly white noise, 14 dB louder than the GO! cue, and the falling "mistake" sound dropped to 0 Hz before it ended.
A second Air prompt replaced four sounds with softer ones, built mainly from sine and triangle tones (`fa41674`).

**How it was checked.** The bots gave the same results as v0.3.0: reflex age 20–23 for fast players, 29–35 for average and 46–54 for slow,
with 0 exceptions. Then I recorded a full run with sound, which is the run in the video.
One gap is left: nobody has checked the new "mistake" sound by ear in this game. My recorded run had no mistake in it, so that sound was only
checked by analysing its waveform.

## What this showed

- **Saying what not to do keeps a diff small.** "Change nothing else" produced a one-line commit.
- **Asking how to verify is worth a sentence.** The agent then named the case its own test plan could not cover.
- **Bots check balance, not experience.** They played hundreds of clean runs of a silent game. A person noticed while testing a recording.

Compared with the terminal, I found it easier to check the diffs in Air.

## Limits

- The JetBrains part is small next to the whole game: three code commits, two README commits and one settings commit.
- Finding the sound bug, headless builds, bot runs and releases were done with Claude Code outside Rider.

# Playtest Discord

A small server is enough. Make `#announcements` read-only for everyone except you. Keep bug reports and feelings in different channels so a crash log does not bury "that strike felt good."

## Channels

| Channel | Purpose |
| --- | --- |
| `#announcements` | Version, download reminder, when the marsh is open. You post. Everyone else reads. |
| `#playtest-chat` | Coordination while people are installing and playing. |
| `#bug-reports` | One thread or message per problem, with the template. |
| `#feedback` | The form answers, after a session. |
| `#lfg` | Who is hosting, join codes, "one more mantis?" |
| Voice: `Marsh` | Drop-in voice for people who cannot get in-game chat working. In-game voice is still the one to test. |

Optional later: `#media` for clips. Skip it until someone actually posts one.

## Pinned messages

### `#announcements`

```
Dragonfly Hunter playtest

This is an early greybox build for friends. Windows 64-bit only.
Download with the private key you were sent, while signed in to itch.io.
Install steps, SmartScreen, and the firewall prompt: docs/playtest/friend-install-guide.md
(or the short version Alec pasted in #playtest-chat).

Current build: <playerVersion> (<label from build-info.json>)
Old builds cannot see this marsh. If join fails with a version message, download again.

The host is the session. When they leave, the marsh ends for everyone.
Friends can see you grow up, but nobody can hurt you or be hurt by you until you molt.
```

Replace the version line on every upload.

### `#playtest-chat`

```
Installing: claim the itch key while signed in. SmartScreen → More info → Run anyway.
If Windows Firewall asks, allow the game on private networks. Do not port-forward.

In game, wait until the top-right panel says you are signed in.
Host private, send the join code here, or use Quick Play for a public marsh.
Hold V to talk once you are in. Headphones if you are in the same room.

Fights between players start after you molt.
Dragonfly: hold right click to focus, let go to strike. Hold Shift to flee.
Mantis: Ctrl to stalk, Space to pounce, right click to grab.
```

### `#bug-reports`

```
One problem per message. Use the template pinned under this note.
Attach Player.log from:
%USERPROFILE%\AppData\LocalLow\DefaultCompany\dragonfly-hunter\Player.log
And the label / playerVersion lines from:
dragonfly-hunter_Data\StreamingAssets\build-info.json

A bug you cannot repeat is still useful if the log is attached.
```

### `#feedback`

```
After a session, answer the questions in the pinned form (or the Google Form, if Alec posted a link).
Say which bug you played. Dragonfly and mantis feel different on purpose.
Only adults can fight each other.
```

### `#lfg`

```
Post: host or looking, public or private, your playerVersion, and the join code if you are hosting private.
Example: "Hosting private 0.1.1, code ABCD, need one mantis."
Close the marsh when you are done so people are not left in a dead session.
Voice channel "Marsh" is for when in-game push-to-talk is the thing that broke.
```

## Bug-report template

```
Build label:
playerVersion:
Windows version:
Dragonfly or mantis:
Stage (juvenile / Young Adult / Prime / Apex Elder):
Online? (alone / hosting / joined)  Players in the marsh:
Voice on? (hold V / open mic / failed):

What you expected:

What happened:

Can you do it again? (yes / no / sometimes)

Player.log: attached
Screenshot: attached / none
```

## Feedback form

Ask these in `#feedback`, or copy them into a Google Form. Keep the scale questions to a number plus one sentence.

1. **Fun.** How much fun was this session, 1 to 5? What moment do you remember?
2. **Which bug.** Did you play dragonfly, mantis, or both? Which one would you pick next time, and why?
3. **The hunt.** Did a strike feel good? When you missed, did you know why? As a mantis, did stalking pay off?
4. **PvP.** Did fights feel fair between a dragonfly and a mantis, and between two dragonflies? When a mantis got you, did you have a chance to dodge?
5. **Wild bugs.** Did the birds, the fish, wild mantises and wild dragonflies feel like the right amount of danger? Was there enough to eat?
6. **Growing up.** How far did you get: Young Adult, Prime or Apex Elder? Did that feel too slow or too fast?
7. **Performance.** Rough frame feel, stutters, and your resolution. Anything that made you stop?
8. **Voice.** Could you hear people at the distance you expected? Did push-to-talk (V) get in the way of Shift and the bite keys? Echo, dropouts, or "voice failed"?
9. **First fix.** If the next build changes one thing, what should it be?
10. **Again.** Would you play another session on this build?

## Optional Google Form

Same questions, with these answer types:

| # | Question | Type |
| --- | --- | --- |
| 1 | Fun, 1 to 5 | Linear scale |
| 1b | The moment you remember | Paragraph |
| 2 | Species you played | Checkboxes: Dragonfly, Mantis |
| 2b | Which you would pick next, and why | Paragraph |
| 3 | Did strikes and stalking feel good? Did misses make sense? | Paragraph |
| 4 | Fight fairness, 1 to 5 | Linear scale |
| 4b | Flee, dodge, and hatch protection | Paragraph |
| 5 | Wild danger, 1 to 5 (1 = empty, 5 = too much) | Linear scale |
| 5b | Fish, birds, wild dragonflies, mantis: anything wrong? | Paragraph |
| 6 | Highest stage you reached | Multiple choice: Juvenile, Young Adult, Prime, Apex Elder |
| 7 | Stutters or frame problems? | Multiple choice: Smooth enough, Some hitches, Hard to play |
| 7b | Resolution and anything that made you stop | Short answer |
| 8 | Voice, 1 to 5 | Linear scale |
| 8b | Push-to-talk, echo, dropouts | Paragraph |
| 9 | The one fix | Paragraph |
| 10 | Play again on this build? | Multiple choice: Yes, Maybe, No |

Turn on "collect email addresses" only if this server is not already limited to the people you sent keys. Do not require a Google account if someone only has Discord.

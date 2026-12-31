# Spell to Play

A Windows (WPF, .NET 10) spelling practice app for deaf and hard-of-hearing children.
Look at the picture, type the word, earn more computer time.

**Status:** Milestone 3 (parent settings, vocabulary management and progress tracking). Windows integration comes in Milestone 4.

## Parent options (🔒 Parent, then the PIN)

- **Overview:** time left, give more time, start a challenge now, start with Windows, change PIN, exit.
- **Settings:** time before a challenge, time earned, words per challenge, which level the timed challenge uses, letter hints on or off. Changes apply straight away.
- **Words:** add, edit and delete words; set level and category; choose a picture (it is copied into the app's data folder); optional clue sentence with `___`.
- **Progress:** each word's status (New, Learning, Difficult, Known), times practised, right first time, wrong tries and last practised. Reset progress from here.

Difficult words come up more often. A word is "Known" after being right first time 3 times in a row, and then comes up only now and then.

## Where data lives

Everything that changes is kept per Windows user in `%LocalAppData%\SpellToPlay`: `words.json`, `settings.json`, `progress.json`, `timer.json`, `parent.json` and an `Images` folder for pictures added in the app. On first run, `words.json` and `settings.json` are copied from the app's `Data` folder. After that, edit words and settings in Parent options; new words added to the app's `Data/words.json` are added to the saved list at the next start (by the watchdog service when installed). Other edits there only affect new users. Saved words are never changed, and deleted words do not come back: `offered-words.json` records which app words have already been offered.

## How the timer and lock work

- The countdown (default 60 minutes, `challengeIntervalMinutes` in `Data/settings.json`) runs while the app is open. Time while the computer is asleep or off is not counted.
- When it reaches zero, a full-screen spelling challenge opens. It stays on top, comes back if the child switches away, and ignores Esc and Alt+F4.
- A small label at the top of the main screen shows the minutes left, over games and other programs. Clicks pass through it. It turns amber at 10 minutes and red at 5, and is hidden during rests and challenges. Turn it off in Parent options > Settings.
- Finishing the challenge earns `rewardMinutes` (default 60) and the countdown restarts.
- Closing the main window only minimises it. The app exits only through **🔒 Parent → Exit**, or when Windows signs out or shuts down.
- The timer is saved to `%LocalAppData%\SpellToPlay\timer.json`, so restarting does not reset it. A challenge that was due reopens straight away.
- **Parent PIN:** chosen on first run, stored as a salted PBKDF2 hash in `%LocalAppData%\SpellToPlay\parent.json`. Five wrong tries pause PIN entry for a minute.
  - **Forgot the PIN?** Close the app (Task Manager), delete `parent.json`, and start the app again to choose a new one.
- **🔒 Parent** options: add time, start a challenge now, start with Windows (per user), see unexpected closes, exit.

This is not a system lock. Ctrl+Alt+Delete, Task Manager and sign-out still work by design. Use a standard Windows child account with Microsoft Family Safety screen-time limits as the backstop.

For testing without touching your real data, set the `SPELLTOPLAY_DATA_DIR` environment variable to another folder before starting the app.

## Build, run and test

You need the .NET 10 SDK. Open `SpellToPlay.slnx` in Visual Studio 2022 17.13+ or JetBrains Rider 2024.3+, or use the command line:

```powershell
dotnet build SpellToPlay.slnx
dotnet run --project src/SpellToPlay
dotnet test SpellToPlay.slnx
```

## Default word list format

Use Parent options > Words to manage words. The default list for new users is `src/SpellToPlay/Data/words.json`:

```json
{ "id": 34, "word": "apple", "level": 1, "category": "Food",
  "imagePath": "Images/apple.jpg", "emoji": "🍎", "clue": "I eat an ___ every day." }
```

- `word`, `id` and `level` are required. Ids must be unique.
- `imagePath` is optional: put the file in `src/SpellToPlay/Images/`. If it is missing, `emoji` is shown instead.
- `clue` is optional: a short sentence with `___` where the word goes. Useful for words a picture cannot show, such as "because". Never put the answer in the clue.

`dotnet test` checks the word list too (unique ids, every word has a picture, clues do not give the answer away).

## Project layout

```text
src/SpellToPlay/
  Models/      SpellingWord, AppSettings, LetterTile
  Services/    SpellingService (rules), ChallengeSession (one challenge), JSON loading
  ViewModels/  MainViewModel, ChallengeViewModel (MVVM, no external libraries)
  Views/       MainWindow, ChallengeWindow (full screen)
  Data/        words.json, settings.json
  Images/      word pictures
tests/SpellToPlay.Tests/   xUnit tests
```

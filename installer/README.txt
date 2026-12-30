SPELL TO PLAY - INSTALLING ON YOUR CHILD'S COMPUTER
====================================================

Before you start
----------------
1. Your child needs their own Windows account, set as a STANDARD user (not an administrator).
   Settings > Accounts > Other users (or Family) > choose the account > Change account type > Standard User.
2. You need an administrator account on the same computer (usually yours).
3. Your child's computer does not need .NET, Rider or an internet connection.

If your child also uses your account
------------------------------------
You can choose more than one account during install, including your own (for example 1,2).
- Spell to Play then also starts when you sign in. To use the computer yourself, press
  the Parent button, enter your PIN and choose Exit. It stays closed until you sign out.
- Your account is an administrator, so anyone using it could stop the watchdog.
  Lock the computer (Windows key + L) whenever you leave it signed in.
- The timer and spelling progress are kept separately for each account.

Install
-------
1. Copy this whole folder to the computer (for example from a USB stick).
2. Sign in to YOUR administrator account.
3. Right-click Install.cmd and choose "Run as administrator".
4. Type your child's account name and choose a parent PIN (4 to 8 digits).
5. Sign out, and let your child sign in. Spell to Play starts within a few seconds.

What it does
------------
- Spell to Play is installed in C:\Program Files\SpellToPlay.
- Words, pictures, settings, the timer and your PIN (stored as a secure hash) are kept in
  C:\ProgramData\SpellToPlay. Your child can read them but cannot change or delete them.
- The "Spell to Play watchdog" service starts the app when your child signs in and restarts it
  within about 10 seconds if it is closed (for example from Task Manager).
- It does NOT block Task Manager, Ctrl+Alt+Delete, sign-out or any Windows safety feature.

Everyday use
------------
- Press the Parent button (padlock) and enter your PIN to give time, change settings, manage words,
  see progress, change your PIN, or exit.
- "Exit" closes the app until your child next signs in.

BSL fingerspelling pictures (Sign it button)
--------------------------------------------
- Easiest: before building the package, put one picture per letter in installer\Signs in the
  project, named a.png to z.png (.jpg also works). They are built into the app.
- To change a sign on one computer only, put a picture with the same name in
  C:\ProgramData\SpellToPlay\Signs. Pictures there are used first. Use your administrator
  account; Windows may ask you to confirm.
- Parent > Settings shows which letters still need a picture, and has an "Open folder" button.
- The Sign it button appears for a word once every letter in it has a picture.
- Reinstalling and Reset keep the pictures in C:\ProgramData\SpellToPlay\Signs.

If something goes wrong
-----------------------
- Sign in to your administrator account. If Spell to Play runs there too, use Parent > PIN > Exit.
- To stop the watchdog straight away: open Services, find "Spell to Play watchdog", and click Stop.
- To remove everything: right-click Uninstall.cmd and choose "Run as administrator".
- If an install or uninstall did not finish, or a folder will not delete: right-click Reset.cmd
  and choose "Run as administrator". It clears everything away, backs up your words, settings
  and pictures into the Backup folder, and shows which program is using anything it cannot delete.
  Install.cmd uses that backup automatically next time.
- Forgot your PIN? Run Install.cmd again as administrator and choose a new one.
  Your words, pictures and settings are kept.

Updating
--------
Build a new package and run Install.cmd again. Your words, pictures and settings are kept.
New words in the package are added to your list. Words you have deleted do not come back.

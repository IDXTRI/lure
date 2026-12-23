# LURE

**L**ets **U**nwanted **R**eaders **E**xpose themselves

Fake passwords that tell you who reads them.

Password-stealing programs are quick and quiet. They read the saved logins of your browsers, your wallets and your keys, and you find out weeks later. LURE puts fake ones beside the places where real ones live. Nobody has a reason to open them. When a program does, LURE tells you which program it was, pauses it if you allowed that, and says in plain words what to do next.

It is a normal Windows program: no driver, no admin rights, no service. It does not touch your antivirus, and it never opens your real passwords.

![The moment a program is caught](docs/images/caught.jpg)

## What it does, measured

A harmless practice thief reads made-up secrets in a made-up home folder, in seven different ways, 20 times each. Other programs kept the PC's processor 73 to 100% busy whenever the load was checked.

| How the thief goes about it | Paused | Real files it reached first | Fake file opened, to paused | Unguarded, it is done in |
|---|---|---|---|---|
| Down a list, one file at a time | 20 of 20 | 0 (0 to 2) of 21 | 0.1 ms (0.1 to 0.7) | 13 ms |
| The same list from the other end | 20 of 20 | 1 (1 to 5) of 15 | 0.1 ms (0.1 to 1.4) | 8 ms |
| Searches by name, random order | 20 of 20 | 0 (0 to 7) of 15 | 0.1 ms (0.1 to 1.9) | 29 ms |
| Searches by name, eight threads | 20 of 20 | 0 (0 to 3) of 15 | 0.1 ms (0.1 to 1.8) | 32 ms |
| One file every 150 ms | 20 of 20 | 0 (0 to 0) of 9 | 0.1 ms (0.1 to 1.8) | 1.5 s |
| Skips links and files that are only online | 20 of 20 | 0 (0 to 3) of 9 | 0.1 ms (0.1 to 1.9) | 6 ms |
| Lets `cmd.exe` read each file for it | 20 of 20 | 0 (0 to 0) of 6 | 0.1 ms (0.1 to 2.1) | 544 ms |

Middle value first, lowest and highest in brackets. "Real files" are made-up files standing where real ones would be, counted from the thief's own notes. The time starts when Windows tells LURE about the opening. In all 140 runs the thief itself was named, also when it used `cmd.exe`, and no other program was accused.

If LURE may only tell and not pause, it is just as quick to know (20 of 20), but the thief finishes: it needs 7 to 9 ms for everything.

Run it yourself: `lure-bench thieves --runs 20`, with `--tell` for telling only. It is in `src\Lure.Bench\bin\Release\net10.0-windows`. Raw results are in [docs/results](docs/results).

### Read these numbers with care

- **All seven thieves were known while LURE was being built.** There is no test yet with thieves that were kept aside. The practice thief can take new ones from `src/Lure.Practice/plans/aside.json`, which is empty.
- **False alarms in ordinary work are not measured yet**: zipping, searching, copying and backups. The rules for them have tests, and a `find.exe` that happened to walk through the practice folder was explained correctly, but that is not a measurement.
- It has never met real malware, and never will in this project.

## What it misses

- **A thief that reads one exact real file.** If it knows the file and wants nothing else, it meets no fake. There is a test that shows this.
- **Files read before the first fake one.** LURE reacts, it does not prevent. How many depends on the order the thief happens to use: up to 7 of 15 above.
- **Programs running as administrator.** A normal program may not pause them. Not tested.
- **Installed programs.** Anything in a folder that only an administrator can change is reported, but not paused.
- **A thief that reads ordinary files first.** That is what a backup or a zip does, so LURE only asks you about it, or stays calm if the program is installed or signed.
- **Malware that hides inside a part of Windows**, that knows LURE, or that closes it. LURE does not protect itself.
- **Possible false alarm:** a backup of only one private folder, such as `.ssh`, looks like a thief. So does a browser that imports passwords.
- **If LURE is ended by force while a program is paused**, that program stays paused until LURE is started again.
- **What was sent before the pause is gone.** That is why the advice starts with the network cable.

LURE does not replace an antivirus.

## Try it

You need Windows 11 and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

```powershell
.\src\Lure\bin\Release\net10.0-windows\lure.exe demo
```

The demo makes a practice home inside the project, opens a page, and waits for you to let the practice thief in. Add `--quick` for the same without the page: it takes a few seconds. Everything it made is removed at the end.

```powershell
dotnet test -c Release
```

### In your own home folder

First see which fake files it would make. This changes nothing:

```powershell
.\src\Lure\bin\Release\net10.0-windows\lure.exe place
```

`place --yes` makes them, `watch` listens, `watch --pause` may also pause, and `remove` takes them away. It never writes into a folder that exists, and removes only files that are still exactly as it made them.

This part has only been tested in practice homes, not in a real one. Some fakes stand where a program you do not have would keep its data, so run `remove` before you install Brave, Electrum, FileZilla or the Amazon command line.

## How it knows who opened a file

Windows has no simple way to ask "who read this file?" The usual answers need admin rights. LURE uses a part of Windows made for cloud drives: a program such as OneDrive can ask to be told when one of its files is opened, and by whom. LURE says that its own fake folders are such a drive. The files are complete and lie on the disk, so a thief sees nothing unusual.

Then it judges by evidence, not by program names: does Windows itself say this is the antivirus or a background service? Did the program open the ordinary files next door too, as a backup does, or only the secrets? Who started it? More in [docs/DESIGN.md](docs/DESIGN.md).

## The fake files

They look right to a program and are worth nothing. Every one says "This is a decoy made by LURE" inside, no value has the format of a real key, and every address ends in `.invalid`, which can never exist. A test checks each file.

## The practice thief

`lure-practice` is harmless on purpose. It has no option to choose a folder. It opens files only when Windows confirms that their real path is inside the practice home, forgets what it read, and has no network code.

## License

MIT

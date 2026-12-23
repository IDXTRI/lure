# LURE

**L**ets **U**nwanted **R**eaders **E**xpose themselves

Fake passwords that tell you who reads them.

Password-stealing programs are quick and quiet. They read the saved logins of your browsers, your wallets and your keys, and you find out weeks later. LURE puts fake ones beside the places where real ones live. Nobody has a reason to open them. When a program does, LURE tells you which program it was, pauses it if you allowed that, and says in plain words what to do next.

It is a normal Windows program: no driver, no admin rights, no service. It does not touch your antivirus, and it never opens your real passwords.

![The moment a program is caught](docs/images/caught.jpg)

## What it does, measured

A harmless practice thief reads made-up secrets in a made-up home folder, in seven different ways, 20 times each. Two busy programs ran beside it, and the processor was 69 to 92% busy.

| How the thief goes about it | Paused | Real files it reached first | Fake file opened, to paused | Unguarded, it is done in |
|---|---|---|---|---|
| Down a list, one file at a time | 20 of 20 | 0 (0 to 2) of 21 | 0.1 ms (0.1 to 0.8) | 9 ms |
| The same list from the other end | 20 of 20 | 1 (1 to 3) of 15 | 0.1 ms (0.1 to 0.2) | 8 ms |
| Searches by name, random order | 20 of 20 | 0 (0 to 6) of 15 | 0.1 ms (0.1 to 0.9) | 35 ms |
| Searches by name, eight threads | 20 of 20 | 0 (0 to 6) of 15 | 0.2 ms (0.1 to 1.9) | 38 ms |
| One file every 150 ms | 20 of 20 | 0 (0 to 0) of 9 | 0.1 ms (0.1 to 1.7) | 1.4 s |
| Skips links and files that are only online | 20 of 20 | 0 (0 to 2) of 9 | 0.1 ms (0.1 to 0.2) | 6 ms |
| Lets `cmd.exe` read each file for it | 20 of 20 | 0 (0 to 0) of 6 | 0.1 ms (0.1 to 1.8) | 285 ms |

Middle value first, lowest and highest in brackets. "Real files" are made-up files standing where real ones would be, counted from the thief's own notes. The time starts when Windows tells LURE about the opening. In all 140 runs the thief itself was named, also when it used `cmd.exe`, and no other program was accused.

If LURE may only tell and not pause, it is just as quick to know (20 of 20), but the thief finishes: it needs 8 to 10 ms for everything.

**Ordinary work: 0 false alarms in 200 jobs, nothing paused.** 30 of them led to a question.

| Job on the whole practice home | Runs | Alarms | "Was this you?" |
|---|---|---|---|
| Zip it (Windows `tar`) | 10 | 0 | 0 |
| Copy it (`robocopy`, `xcopy`) | 20 | 0 | 0 |
| Copy it with 16 threads (`robocopy /MT:16`) | 100 | 0 | 0 |
| Search all files (`findstr`, `grep`) | 20 | 0 | 0 |
| List all files | 10 | 0 | 0 |
| Search and copy only Documents | 10 | 0 | 0 |
| Zip or checksum everything with a PowerShell script | 20 | 0 | 20 |
| Copy only the `.ssh` folder | 10 | 0 | 10 |

The questions are on purpose. A script can do anything, and copying only `.ssh` is what a thief does too.

Run it yourself: `lure-bench thieves --runs 20 --busy`, with `--tell` for telling only, and `lure-bench ordinary --runs 10`. It is in `src\Lure.Bench\bin\Release\net10.0-windows`. Raw results are in [docs/results](docs/results). Two series ran side by side.

### Read these numbers with care

- **All seven thieves were known while LURE was being built**, and so were the ordinary jobs. Both sets found faults that were then fixed. There is no test yet with thieves that were kept aside. The practice thief can take new ones from `src/Lure.Practice/plans/aside.json`, which is empty.
- **The ordinary jobs are tools that come with Windows and Git.** Backup programs, cloud drives and other antivirus products were not tried.
- It has never met real malware, and never will in this project.

## What it misses

- **A thief that reads one exact real file.** If it knows the file and wants nothing else, it meets no fake. There is a test that shows this.
- **Files read before the first fake one.** LURE reacts, it does not prevent. How many depends on the order the thief happens to use: up to 6 of 15 above. Once, in a test on a busy PC, a thief had read its whole short list before it was paused.
- **Programs running as administrator.** A normal program may not pause them. Not tested.
- **Installed programs.** Anything in a folder that only an administrator can change is reported, but not paused.
- **A thief that reads ordinary files first.** That is what a backup or a zip does, so LURE only asks you about it, or stays calm if the program is installed or signed.
- **Malware that hides inside a part of Windows**, that knows LURE, or that closes it. LURE does not protect itself.
- **Possible false alarm:** a backup program that takes only one private folder, or a browser that imports passwords, looks like a thief.
- **A thief that hides behind a copy tool.** If a program starts `robocopy` and is gone before LURE can see it, LURE only asks.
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

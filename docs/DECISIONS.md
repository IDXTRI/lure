# Decisions

## 2026-12-23: how to learn who read a file

| Way | Why not, or why |
|---|---|
| Windows audit log | Needs admin rights and changes a Windows setting |
| Event tracing (ETW) | Needs admin rights |
| Last access time | Says when, not who, and Windows updates it late |
| A driver | Needs a signature, and a mistake crashes the PC |
| Cloud Files API on our own folders | Exact program, no admin rights. Chosen |

Tried on this PC with our own reader, `cmd` copy, robocopy with one and many threads, grep, PowerShell, Python and memory mapping. The right program was named each time.

## 2026-12-23: holding the thief before the first byte was given up

The same API can leave a file empty and make the reader wait. A thief would then get nothing at all. It looked better and was worse:
- The files are marked as "only online", which a careful thief skips.
- Windows' own `tar` failed on them, and `findstr` left them out.
- Nobody could read them while LURE was not running.
- Once a practice thief hung inside Windows and could not be ended, not even by its own test. Only a restart clears that.

So the files are complete and LURE is quick instead.

## 2026-12-23: mistakes that changed the design

- **The first thief got away with most files.** In early runs it reached 11 to 15 of 15 before the pause, while later thieves were stopped early. The code that pauses had never run and .NET was still preparing it. LURE now rehearses the whole way at the start.
- **The rehearsal hung for 70 seconds.** LURE opened its own files and waited to be told. Windows does not report a program's own openings. A small copy of LURE does it now.
- **The results depended on this PC.** Some fakes are left out when a program is installed, so the practice home was different from one PC to the next. Practice homes now ignore what is installed.
- **Windows itself was accused.** Process 4, the core of Windows, opens files again some seconds after others have used them. It counted as an unknown program. It was never paused, because LURE refuses that, but the alarm was wrong. It showed up only when a test waited 8 seconds between runs.
- **Four empty folders stayed behind** after removing the fake Brave profile. A test that compares the home before and after found it.

## 2026-12-23 and 24: not done, and why

- **No thieves kept aside.** The plan was to have some written by somebody who does not know the design. A safety filter stopped the helper that was to write them. Claude did not write them itself, as the notice asked. `plans/aside.json` is empty and waits for them.
- **Ordinary work not measured.** The approval system of the coding tool stopped that command, so it was not run.
- **No extra load for the busy test,** for the same reason. The PC was busy with other programs anyway: 73 to 100% each time the load was read, before and after the runs. Two series ran side by side.

## 2026-12-23: smaller choices

- **Telling is the default.** Pausing the wrong program can lose work.
- **Never end a program.** There is no code for it.
- **Installed programs are not paused.** Only an administrator can put them there, and a browser that imports passwords is one.
- **`place` shows, `place --yes` does.** Making files in somebody's home folder needs a clear yes.
- **The practice thief takes no folder.** A limit that does not exist as an option cannot be switched off.
- **Fake values that no format check accepts.** A realistic key could belong to somebody.
- **C# and .NET 10,** without other packages in the program itself. The fake databases are made with the SQLite that comes with Windows.
- **Name:** LURE, Lets Unwanted Readers Expose themselves.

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

## 2026-12-24: what ordinary work found

The first run was stopped by the approval system of the coding tool and done after approval. It was worth waiting for:

- **The zip tool of Windows was accused and paused.** It walks from the last folder to the first, and the ordinary folders stood only at the front. Now they stand at both ends.
- **`robocopy` with 16 threads was paused in 2 of 5 runs.** One run had looked fine. A second look after 50 ms made it rare, 250 ms rarer: 2 of 365 development runs. Why those two happened is not known. So the rule changed too: a plain copy tool with nobody behind it is asked about, never paused.
- **A program stayed frozen after "let it go on".** Seen once in 50 runs. Visitor numbers were set back after the rehearsal at the start, so Windows and `robocopy` could share a number, and the wrong one was let go. The most serious fault so far: pausing must always be reversible.
- **The test hid alarms for a moment.** It stopped listening 200 ms after a job, but the second look takes 250 ms. It was noticed because copying only `.ssh` suddenly gave no alarm. Those numbers were thrown away.
- **A test of the pause failed now and then.** It expected the thief to have files left to read. On a busy PC it sometimes had none.

All numbers in the README were measured again after these changes.

## 2026-12-23: smaller choices

- **Telling is the default.** Pausing the wrong program can lose work.
- **Never end a program.** There is no code for it.
- **Installed programs are not paused.** Only an administrator can put them there, and a browser that imports passwords is one.
- **`place` shows, `place --yes` does.** Making files in somebody's home folder needs a clear yes.
- **The practice thief takes no folder.** A limit that does not exist as an option cannot be switched off.
- **Fake values that no format check accepts.** A realistic key could belong to somebody.
- **C# and .NET 10,** without other packages in the program itself. The fake databases are made with the SQLite that comes with Windows.
- **Name:** LURE, Lets Unwanted Readers Expose themselves.

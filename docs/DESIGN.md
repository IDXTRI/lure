# Design

One sentence: put fake secrets where thieves look, and ask Windows who opened them.

## What already exists

Fake secrets are an old idea. This was a look at web pages on 2026-12-23, not a test of these products.

| What | How it works | Difference |
|---|---|---|
| [Canarytokens](https://help.canary.tools/hc/en-gb/articles/360017482297) | A free file or folder that sends you a message when it is touched | Made for finding out *that* somebody was there. It does not name the program |
| [Honey files in Rapid7 InsightIDR](https://docs.rapid7.com/insightidr/honey-files/) | Fake files on company file servers | For companies, and for access over the network |
| [Zscaler Deception](https://www.zscaler.com/blogs/product-insights/countermeasures-ai-enabled-attacks-start-deception) and similar | Fake logins across a whole company, watched for use | Commercial. They notice when a fake is *used*, LURE when it is *read* |
| [DecoyGuard](https://github.com/EmreTheConq7ueror/decoyguard) | Fake files for one PC, read events from the Windows audit log, can pause the program | The closest relative. Exact detection needs admin rights. Its page gives no measurements |
| [honeyfile-guard](https://github.com/DanielGodriNeto/honeyfile-guard) | The same log, ends the program | Needs admin rights, and kills first |
| [Velociraptor honey files](https://docs.velociraptor.app/exchange/artifacts/pages/windows.detection.honeyfile) | Fake files watched through Windows event tracing | For security teams, needs admin rights |

Research: Yuill and others described honey files in 2004. [Bowen's thesis](https://www.cs.columbia.edu/~angelos/Papers/theses/bowen_thesis.pdf) (Columbia) is about making decoys believable. A [2019 paper](https://pure.royalholloway.ac.uk/files/33861604/dimva19_paper83_final.pdf) shows how ransomware can recognise decoys. [WithSecure](https://labs.withsecure.com/archive/using-windows-file-auditing-to-detect-honeyfile-access) wrote about the audit log and its noise from the search service.

What LURE adds: the exact program without admin rights, a pause in well under a millisecond in the middle case, a way to tell going through everything from picking out secrets, and published numbers with the misses beside them. None of the pages found uses the Cloud Files API for this.

## How it finds the reader

The [Cloud Files API](https://learn.microsoft.com/en-us/windows/win32/api/cfapi/ne-cfapi-cf_callback_type) is what OneDrive uses. A program registers a folder as its "sync root". Windows then calls it when a file there is opened, with the process number and the path of the program.

LURE registers each of its own fake folders, writes normal files, and marks them as belonging to that folder. The files keep their full content on the disk. HALT, the sister project, decided against this API because it would have changed the user's own files. LURE only ever marks files it made.

Good to know:
- Windows does not report LURE's own openings. To check that a folder answers, LURE starts a small copy of itself that opens a file there.
- The same check goes through the real pause, once. Without it the first thief met code that had never run and got 2 to 3 ms instead of 0.1.
- Python and Node see ordinary files. PowerShell and .NET see a "reparse point" mark. A thief could use that to recognise the fakes.
- When LURE is not running, the files stay readable and nobody is told.

## Who is it?

| Evidence | Meaning |
|---|---|
| Runs as protected antimalware, a mode only Windows can give | The antivirus |
| Process 4, or runs outside the user's session | Windows itself, or a background service such as search |
| `explorer.exe` from the Windows folder, which only an administrator can change | The user, browsing |
| A tool such as `cmd`, Python or robocopy | Look at who started it |
| Anything else | The program itself |

A name alone counts for nothing. Malware likes to call itself `svchost.exe`.

## Picking or going through everything?

Five of the fake folders hold nothing of value. They are named so that they come first in an alphabetical walk, from either end: some programs, such as the zip tool of Windows, go from the last folder to the first. A backup, a search or a zip opens them. A thief has no reason to.

| Opened | Verdict | Pause? |
|---|---|---|
| Only ordinary files | Nothing | no |
| Secrets, by antivirus, service or desktop | Quiet, written under "Earlier" | never |
| Two or more ordinary files first, then secrets, by an installed or signed program | Quiet | no |
| The same by an unknown program or a script | Asks: was this you? | no |
| Secrets, by another part of Windows such as Notepad | Asks | no |
| Secrets, by a plain copy, zip or search tool with no other program behind it | Asks | no |
| Secrets, by an installed program | Alarm | no |
| Secrets, by anything else | Alarm | yes, if the user allowed it |

Copy tools with many threads open files at the same moment, so a secret can come first by chance. A plain file tool therefore gets a second look a quarter of a second later. If another program started the tool, that program is responsible and is judged at once.

## Pausing

Pausing is off unless the user asks for it. LURE suspends the program and everything it started. It has no code that ends a program. The pause ends when the user says "this was me", when LURE closes, and, after a crash, when LURE starts again: the list of paused programs is on the disk, with their start times, so a reused process number is never touched.

LURE refuses to pause itself, anything above itself, and anything that belongs to Windows or the antivirus. In the tests and the demo it may pause only what it started.

## The files

| Where | When |
|---|---|
| A second profile beside Chrome, Edge and Firefox, and `.ssh\backup` | Only if you have that program |
| Brave, Electrum, FileZilla, `.aws` | Only if you do not have it |
| Five ordinary folders | Always |

LURE writes a list of what it will make before it makes it. Removing compares each file with that list and leaves alone what has changed.

## The page

It is served on this PC only, and asks for a random key that is made at every start. Names of programs and folders are always set as text, because malware can choose its own name.

# Progress

## 2026-12-24: first version

Works:
- Fake secrets for browsers, wallets, keys and server logins, placed and removed without a trace in a practice home
- Names the program that opens one, also when it uses `cmd.exe`
- Pauses it, keeps it paused, lets it go
- 140 of 140 practice thieves paused, on a busy PC
- A demo, a page with a quiet, an unsure and an alarm state
- 0 false alarms and nothing paused in 200 ordinary jobs, with 30 questions
- 99 tests pass

Not done or not tested:
- Backup programs, cloud drives and other antivirus products
- Thieves that were kept aside while building
- A real home folder. `place --yes`, `watch` and `watch --pause` have only run their parts in practice homes
- Programs running as administrator
- How the antivirus and the search index behave over days
- Real malware (and it never will be)

Next, in this order:
1. Thieves written by somebody else
2. A week in a real home folder, telling only
3. Real backup programs and cloud drives
4. Find out why `robocopy` was still accused in 2 of 365 development runs
5. Make the fakes harder to recognise for programs that look at the "reparse point" mark

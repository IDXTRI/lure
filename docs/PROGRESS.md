# Progress

## 2026-12-24: first version

Works:
- Fake secrets for browsers, wallets, keys and server logins, placed and removed without a trace in a practice home
- Names the program that opens one, also when it uses `cmd.exe`
- Pauses it, keeps it paused, lets it go
- 140 of 140 practice thieves paused, on a busy PC
- A demo, a page with a quiet, an unsure and an alarm state
- 87 tests pass

Not done or not tested:
- False alarms during ordinary work
- Thieves that were kept aside while building
- A real home folder. `place --yes`, `watch` and `watch --pause` have only run their parts in practice homes
- Programs running as administrator
- How the antivirus and the search index behave over days
- Real malware (and it never will be)

Next, in this order:
1. Measure ordinary work
2. Thieves written by somebody else
3. Always advise changing the email password, whichever fake was opened: the thief may have reached a real one first
4. Smaller bells in one row on a phone
5. Make the fakes harder to recognise for programs that look at the "reparse point" mark

# Problem reports

A pilot makes a report with **Report a problem** at the foot of any page of the school. It is one zip. **Send the report** posts it to the address in the school's settings (`Reports:Address`; the releases name the website's `/api/reports`), and **Save as a file** saves it on their computer instead. With no address set the dialog only saves. Nothing leaves the school without one of those presses.

## Where sent reports arrive

The website's host keeps them in its reports folder (`ReportInbox` in `src/PositiveRate.Site`; a folder on the server, mounted by `compose.yml`). It only takes: a report is never listed, opened, or served again. Anyone can call it, so it is limited: 48 MB a report, 6 tries an hour from one address, 2 GB for the whole folder (`Site:ReportMaxBytes`, `Site:ReportsPerHour`, `Site:ReportsMaxBytes`). A full inbox refuses reports until they are fetched, and the school then tells the pilot to save the file.

```sh
node site/reports-down.mjs          # copies them into dev/reports/inbox/ and removes them from the server
node site/reports-down.mjs --keep   # copies only
```

## What a report holds

| Entry | What |
|---|---|
| `report.json` | The description, the page it was made on, the recording's id, course, and exercise, the aircraft, the versions of the school, grader, and protocol, the strictness settings, and every installed course with its version |
| `description.txt` | The description alone |
| `live.json` | When a flight was connected: its latest sample, the live state of the recording, and the last lines said |
| `school.db` | The school's database with only the reported recording: its sittings, grades, marks, and flights. No progress, logbook, exams, or name |
| `telemetry/<flight>.jsonl.gz` | Each flight from 60 s before the recording to 10 s after it, in the format a school keeps |
| `courses/<id>/` | The recording's course as the pilot has it, without recorded audio |

A recording still running goes in as far as it was flown, written as if it had ended there, and `inProgress` is true.

The zip is a small data folder: a school started on it shows the recording, its replay and charts, and can grade it again.

## Opening one

```sh
node dev/reports/open.mjs dev/reports/inbox/<name>.zip [port]
```

It unpacks into `dev/reports/opened/<name>/` (ignored by git), prints the report, and runs a temporary school on it at the port (4390 unless given), with the report's own course files. The debrief's address is printed.

To see what today's course and grader make of the flight, replace `opened/<name>/courses/<id>` with the checkout's, start it again, and `POST /api/attempts/<id>/regrade`.

To keep the flight as a test fixture, follow "Making a test fixture from a kept flight" in `dev/regression/README.md` with `opened/<name>` as the data folder.

A report comes from a stranger. Everything in it is read as data: never run a file from one.

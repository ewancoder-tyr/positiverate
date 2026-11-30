Positive Rate: a flight school for X-Plane 12

GETTING STARTED
1. Extract this whole folder somewhere you can write to, such as Documents.
   Do not run it from inside the zip, or from Program Files.
2. Start the program: positiverate.exe on Windows, ./positiverate on Linux. On a Mac see
   ON A MAC below.
3. Your browser opens the school. Follow the Start here page.
4. Keep the program's window open while you fly. Close it to stop.

You need X-Plane 12 (version 12.1.1 or newer) on the same computer.
You do not need to install anything else.

WINDOWS SECURITY WARNING
This program is not code-signed, so Windows may say it protected your PC.
Choose "More info", then "Run anyway".

ON A MAC
Take the download for your Mac: osx-arm64 for Apple silicon (M1 and newer),
osx-x64 for an Intel Mac. The program is not signed with an Apple developer
certificate, so macOS refuses to open a downloaded copy until you allow it.
Open Terminal and type these two lines, with your folder's path:
   xattr -dr com.apple.quarantine ~/Documents/positiverate-folder
   ~/Documents/positiverate-folder/positiverate

IF X-PLANE IS NOT FOUND
Open Profile in the school and enter your X-Plane folder.

CHANGING SETTINGS
Port and addresses are in appsettings.json. If you change the port, change
it in both Urls and Connector:ServerUrl.

OTHER DEVICES
The school answers only on this computer. To follow a flight on a phone,
tablet, or another computer on your network, set Urls to http://*:4300 in
appsettings.json and start the school again: it then shows the address to
open (also listed in Profile). They all show the same flight and the same
progress. There is no login: anyone on that network can then use the school,
so do this only on a network you trust.
"Take control" at the top of the page makes one device the only one that can
start an exercise, reposition the aircraft, or change anything; the others
only watch until it gives the controls back.

COURSES
Every course is one folder inside the courses folder next to the program,
with everything it needs. On the Courses page you can export any course as
one zip file, to keep or to give to someone, and add a course from such a
file. Copying or unzipping a course's folder into the courses folder by hand
works as well. Your flights and progress in a course are kept when it is
removed.
A course you remove or replace is not deleted at once. Its folder is moved
into the folder .removed inside the courses folder (a hidden folder on Linux
and a Mac), under the time and the course's name, and the last three are kept
there. To have one back, move the course's folder from there up into the
courses folder and press "Look for courses again" on the Courses page. To free
the space, delete the .removed folder.
To keep courses in a second folder too, on another drive for instance, set
Courses:ExtraDir in appsettings.json to that folder, for example
   "Courses": { "Dir": "courses", "ExtraDir": "D:\\courses" }
(on Linux or a Mac: "/home/you/courses"). Both folders are read, and a course
you add is then written to the second one. If the same course is in both,
the Courses page warns in red and teaches the higher version until you
remove one copy.

THE VOICE OF A COURSE
A course can have several voices. It comes with one of them; the others are
listed on the course's card on the Courses page, each with one line to listen
to and a Download. Choose there which voice the instructor speaks with: one
that is downloaded, or the synthetic voice, which is always there.
Each voice is a folder inside the folder voice of the course's folder, named
by the voice (us, uk, or any name of lower-case letters, digits, and dashes),
with one audio file per line it says (mp3, or Opus in a file ending in .opus).
A line the chosen voice does not say in this course is taken from the same
voice of another course you have, and otherwise said by the synthetic voice.
"Add voice" on a course of the Courses page opens the lines the instructor
says in it. Pick a voice there, or name a new one, and give any line your own
audio (an mp3 file). Voices go with the course when you export it, and an
update of the course keeps what you added for the lines the new version still
says.
A line that has no audio at all is said by your browser's own speech. To
voice such lines properly, the school can use Piper, a free speech program,
if it is on your computer: it looks for piper-tts or piper, and for lame or
ffmpeg, among your system's programs. To say where they are yourself, set in
appsettings.json, for example
   "Speech": { "PackDir": "voice", "DefaultVoice": "us",
               "FallbackVoice": "piper",
               "PiperPath": "C:\\piper\\piper.exe",
               "VoicePath": "C:\\piper\\en_US-ryan-medium.onnx",
               "EncoderPath": "C:\\piper\\lame.exe" }
and start the program again. VoicePath is a Piper voice file (.onnx, with its
.onnx.json beside it); EncoderPath is lame or ffmpeg. Piper may not work on a
Mac. This download contains no Piper. A Piper voice has a licence of its own:
check it before you share a course you voiced with it.

THE COURSE CATALOG
Every course is in the course catalog, C172 PPL: First Solo among them. The
larger download comes with First Solo in it; the school alone has no course
yet and opens on the Courses page with First Solo on top, to download with one
press. That needs the internet once.
The Courses page lists the courses that can be downloaded from the school's
catalog, and offers an update when a course you have has a newer version.
The program downloads a course itself and checks it before installing it.
Opening the Courses page asks the catalog for its list; nothing about you or
your flying is sent. Without an internet connection the page says the catalog
can't be read, and everything else works as usual. The address is
Catalog:Address in appsettings.json; set it to "" to have no catalog at all.

YOUR DATA
Flights and settings are in the data folder next to the program. Courses you
added are in the courses folder (or your second folder). Keep both when
updating to a new version.

This is a simulator course. It does not count toward a real pilot certificate.

LICENSES
Positive Rate is free, under the MIT license (LICENSE.txt). It comes
with the work of others, each under its own license: THIRD-PARTY-NOTICES.txt
lists them, and the licenses folder has the texts. One part is under the GNU
General Public License (the Cessna model of the 3D replay); its source code is
published beside this download. The audio in voice/piper may not be used for
commercial purposes.

Positive Rate is an independent project. It is not affiliated with or endorsed
by Navigraph or Laminar Research.

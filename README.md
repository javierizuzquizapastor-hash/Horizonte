# Horizon PC

**English** · [Español](README.es.md)

**A cleaner, easier Windows, with a mascot that looks after your PC.** In English and Spanish.

Horizon PC puts a simple menu, taskbar and settings on top of Windows, plus a mascot that lives on your screen: it checks your security, speeds up your PC, answers questions and does what you ask. Everything happens inside your computer.

> It was called Horizonte up to version 1.0.12. If you already have it, it updates itself and keeps your settings.

![The mascot giving a warning](docs/img/en/mascota.png)

## Install

1. Download **Horizon-PC-1.3.0.exe** from **Releases** (1.1 GB). Everything is inside.
2. Open it and choose:
   - Your **language**, at the top.
   - **Basic version** (just the essentials) or **Standard version** (everything in view). You can switch whenever you like in Options, without reinstalling.
   - Whether to include the **AI** for conversations, which takes up 1 GB. You can add it later.
3. Press **Install**.

> Windows may warn you that it doesn't recognise the program, because it isn't signed with a paid certificate. If so: "More info" → "Run anyway". Before that, you can check that the file is the original by comparing its fingerprint with `SHA256.txt`:
> `Get-FileHash .\Horizon-PC-1.3.0.exe`

You need Windows 11, or an up-to-date Windows 10 (2004 or later; still being tested), 64-bit, 4 GB of memory (8 GB for the AI to run well) and 2.5 GB free during the full installation.

## The mascot

It peeks out from behind the taskbar. Tap it and talk to it, write to it in the island at the top (`Ctrl + Alt + S`) or drag a file onto it: it answers in speech bubbles. If you don't want it, right-click → "Remove the mascot".

| You can say | And it does this |
| --- | --- |
| "Check my PC" | Looks at antivirus, firewall, disk, memory and startup, and suggests fixes |
| "Why is my PC so slow?" | Shows you what uses the most |
| "Is this file safe?" (or drag it) | Checks who signed it, where it came from and whether it has a virus |
| "Remove Spotify from startup" | It stops opening by itself when you turn the PC on |
| "Dark mode and volume to 30" | Both things, one after the other |
| "Game mode" | Holds back what isn't needed; when you finish, everything goes back |
| "Undo that" | The last thing it changed goes back to how it was |

- **It comes out to tell you** if something is wrong: the PC is overheating, an app is eating the memory, a new program has slipped into startup, a download is worth checking, low space, the battery… You choose what about.
- **You can customise it**: name, shape, colour, size, way of speaking, quick buttons and your own routines ("movie mode" → dims the light, turns the volume up…).
- **It asks** before doing anything that can't be undone, unless you ask for it in so many words. The AI only talks: what happens by itself, such as freeing memory, follows fixed rules, is written down and can be turned off in Automatic.

## And also

- Its own start menu, taskbar and Settings, light or dark, with a matching wallpaper.
- Set it up your way: colour, taskbar clock and buttons, where the island goes, what each panel shows, your websites, the order of everything and every shortcut.
- An island at the top and a side panel with whatever you choose: calculator, notes, translator, transcriber, WhatsApp, music…
- More than 40 utilities: disk map, duplicate files, backups, arranging windows, reading text off the screen, sending files to your phone…
- Shortcuts for everything (`Ctrl + Alt + K` shows the list) and a game panel (`Ctrl + Alt + G`).
- A search that finds any setting, and things that happen by themselves: warm light, light by day and dark by night, breaks.
- It analyses the whole disk, your programs and your components, and says what it would change first and why.
- An in-depth analysis that measures the PC while you use it and finds the bottleneck.
- Automatic game mode tuned for each PC, with MSI Afterburner and RivaTuner if you want them.
- Wi-Fi improvement: turns off its power saving, looks for the best band and channel, and stops network scans while you play.
- Cleanup, startup programs and performance.
- Everything it changes is written down and can be undone, one by one or all at once.

![Choosing the look and the wallpaper](docs/img/en/aspecto.png)

![Talking to it in the island](docs/img/en/islita.png)

![Customising the mascot](docs/img/en/personalizar.png)

## Privacy

There are no accounts, no statistics and no Horizon PC servers. The AI thinks inside your computer, and under each answer you can see what data it used. If you ask something that isn't about your PC, it searches the internet for your question (DuckDuckGo, or Wikipedia and Bing), without your name or any data from your PC; it checks the weather on Open-Meteo with the place you say (if it doesn't know it, it looks it up on Photon, from OpenStreetMap). You can turn that off in Options → AI. Otherwise, Horizon PC only uses the internet when you open something that needs it: a website or search, the videos and music in the side panel, downloading another AI model (from Hugging Face), installing programs, or testing your connection. Apart from that, once a day it looks on GitHub for a new version, without sending anything of yours; you can turn it off in Options → Updates. Sending files to your phone goes over your own Wi-Fi and never leaves home. What you say is turned into text inside your PC with [Whisper](https://github.com/ggml-org/whisper.cpp), which is downloaded the first time you use your voice (200 MB); the recording is deleted straight away. The microphone only listens when you tap the mascot, unless you turn on "hey Sol".

The included AI is small so that it works on any PC: **it can make mistakes**.

## Updating

Horizon PC tells you when there's a new version and installs it itself: it's just a few MB and keeps your settings and the AI. You can also do it in Options → Updates, or by saying "update Horizon PC". Every update is signed and checked before it's installed. From 1.0.1 or earlier you have to install 1.3.0 by hand, on top.

## Changing the language

It starts in the language of your Windows: Spanish or English. Change it at the top of the installer, or later in Options → Language.

## Removing it

Horizon PC → **Uninstall Horizon PC**, or from Windows' installed apps. It puts your settings back as they were and deletes the AI.

## Code signing policy

Horizon PC isn't signed yet: it is applying for free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org). Once approved, signed releases will follow these rules:

- Only the installer and program built by [GitHub Actions](.github/workflows/instalador.yml) from the code in this repository are signed. Third-party parts ([list](TERCEROS.md)) are included as their authors publish them.
- Committers, reviewers and approvers: [javierizuzquizapastor-hash](https://github.com/javierizuzquizapastor-hash). Every release is approved by hand.
- Privacy policy: see [Privacy](#privacy). System changes are recorded and can be undone, and [uninstalling](#removing-it) puts everything back.

## For developers

C# and WPF, with nothing to install: it's built with the compiler that comes with Windows.

```powershell
scripts\Compilar.ps1              # leaves bin\Horizonte.exe
scripts\Traer-IA.ps1 -Destino <folder>   # downloads the AI that goes in the installer (1.1 GB)
scripts\Empaquetar.ps1 -IA <folder>   # makes the installer
```

`-IA` is a folder with `motor\` ([llama.cpp](https://github.com/ggml-org/llama.cpp)), the [Qwen2.5-1.5B-Instruct](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF) model and their licences.

The code, its comments and its texts are in Spanish. The English is in `src\ingles.txt` and `Compilar.ps1` puts the two together, so fixing a translation only means changing that file. What people say in English is understood in `src\Idioma.cs`.

`scripts\Test-Beta.ps1` runs the tests. **They change real Windows settings and uninstall Horizon PC**: only on a test machine, with `$env:HORIZONTE_PRUEBAS = '1'`.

## Licence

Horizon PC is free software under the [GPL-3.0](LICENSE) licence: you can use it, study it, change it and share it. If you distribute your own version, it must carry this same licence and offer its code. It comes with no warranty.

Other authors' work has its own licences: they're in [TERCEROS.md](TERCEROS.md).

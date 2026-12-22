<p align="center"><img src="docs/logo.png" width="96" alt=""></p>

# Xob

**Deutsch** · [English](#english)

Xob bündelt die kleinen Helfer von loaleo in einem Fenster: **Ipmok** (früher Etsik) für einen ruhigen Laptop, **Xifez** gegen ablenkende Tabs, dazu **Dur-Moll-Trainer** und **Prise** mit einem Klick im Browser. Beim ersten Start ist alles aus: Du wählst selbst, was Xob für dich tut.

**[⬇ Xob herunterladen](https://github.com/loaxleo/Xob/releases/latest/download/Xob.zip)** · Windows 10 und 11

<p align="center"><img src="docs/xob.png" width="800" alt="Startseite von Xob"></p>

| App | Was sie tut | Wo |
|---|---|---|
| Ipmok | Fokus (Ton aus, per Tastenkürzel), PC-Check, C: aufräumen, Platzfresser, Akku-Verlauf, WLAN-Regeln | im Xob-Fenster |
| Xifez | Ein Kreuz mit Augen schließt ablenkende Tabs und Apps, nach Zeitplan oder Pomodoro | im Xob-Fenster |
| Dur-Moll-Trainer | Dur und Moll hören üben | im Browser |
| Prise | Rezepte sammeln | im Browser |

## Installieren

1. ZIP herunterladen und entpacken (Rechtsklick → Alle extrahieren).
2. Im Ordner `Install.cmd` doppelklicken. Fragt Windows nach, auf «Weitere Informationen → Trotzdem ausführen» klicken.
3. Xob öffnet sich. ZIP und Ordner verschwinden von selbst.

Sind Etsik oder Xifez schon installiert, ziehen sie mit allen Einstellungen und Daten in Xob um. Ihre alten Programme, Verknüpfungen und Einträge verschwinden.

## Befehlspalette und Tastenkürzel

Die Befehlspalette (zuerst aus, unter Einstellungen einschalten) öffnet jede Aktion per Tastatur, auch bei geschlossenem Fenster. Vorgeschlagen ist Win+Alt+X. Alle Tastenkürzel lassen sich unter Einstellungen ändern: anklicken und neues drücken. Benutzt Windows oder ein laufendes Programm das Kürzel schon, kommt eine Meldung und das Feld ist wieder leer. Kürzel, die nur innerhalb eines anderen Programms gelten, kann Xob nicht erkennen.

## Updates

Xob sucht von selbst nach neuen Versionen und zeigt oben links «… installieren». Ein Klick auf die Versionsnummer sucht sofort. Unter «Versionshinweise» stehen alle Änderungen, auch die bisherigen von Ipmok und Xifez.

## Deinstallieren

Windows-Einstellungen → Apps → Xob → Deinstallieren.

## Technik

Xob wird beim Installieren auf deinem PC aus dem Quellcode gebaut, mit dem C#-Compiler, der in Windows steckt (`src/Xob.cs`, `src/etsik`, `src/xifez`). Die Versionsnummer steht nur in `src/Version.cs`. Programm: `%LOCALAPPDATA%\Programs\Xob`, Daten: `%LOCALAPPDATA%\Xob`, `…\Etsik` (Ipmok), `…\Xifez`.

---

## English

Xob puts loaleo's small helpers into one window: **Ipmok** (formerly Etsik) for a calm laptop, **Xifez** against distracting tabs, plus **Dur-Moll-Trainer** and **Prise** one click away in the browser. At the first start everything is off: you choose what Xob does for you.

**[⬇ Download Xob](https://github.com/loaxleo/Xob/releases/latest/download/Xob.zip)** · Windows 10 and 11

**Install:** extract the ZIP, double-click `Install.cmd` (if Windows asks: "More info → Run anyway"). Xob opens; the ZIP and folder are removed. Installed Etsik and Xifez move in with all their settings and data.

**Shortcuts:** the command palette (off at first, turn it on under Settings) runs everything by keyboard. Every shortcut can be changed under Settings; if Windows or a running program already uses it, Xob says so and empties the field.

**Updates:** Xob looks for new versions by itself; a click on the version number checks right away. "Release notes" lists every change, including Ipmok's and Xifez's.

**Uninstall:** Windows Settings → Apps → Xob → Uninstall.

MIT License

Schriften / fonts: Inter, Cal Sans (SIL Open Font License, `src/fonts`)

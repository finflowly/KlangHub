# Bekannte Fallen

Dinge, die in diesem Projekt schon einmal Stunden gekostet haben. Jede Zeile hier steht, weil der
Fehler nicht dort saß, wo er sich zeigte. Die ausführliche Begründung steht jeweils in der
Commit-Nachricht; hier steht, woran man sie wiedererkennt.

## Audio-Aufnahme (NAudio 3)

**`WasapiRecorder.Dispose()` joint den Capture-Thread ohne Timeout.** `StopRecording()` schreibt nur
ein Flag. Zwischen `StartRecording()` und dem Moment, in dem der Capture-Thread selbst
`captureState = Capturing` schreibt, wird dieses Flag überschrieben — der Stopp geht verloren, die
Schleife endet nie, der Join kommt nie zurück. KlangHub lief genau hinein, weil die Engine beim Bauen
Capture startet und `MainForm_Load` Millisekunden später die Einstellungen anwendet.

*Symptom:* Die App wirkt beim Start abgestürzt — keine Geräteliste, „Suche nach Geräten…" bleibt
stehen, das Fenster reagiert nicht auf das X. Gemessen: drei von sechs Starts.
*Erkennungsmerkmal:* `dotnet-stack report -p <pid>` zeigt den UI-Thread in `Form.OnLoad` →
`LoopbackCaptureEngine.StopRecording` → `WasapiRecorder.Dispose()` → `Thread.Join()`.
*Lösung:* `LoopbackCaptureEngine.StopRecording` hängt die Handler ab, übergibt den Recorder an einen
eigenen Thread und legt den Stopp alle 20 ms nach, bis der Recorder sich als gestoppt meldet — erst
dann der Join. Der Capture-Thread ist `IsBackground`, ein hängender hält den Prozess also nicht am
Leben. (Commit `c3fd380`)

**Regel:** Nie den Capture-Thread vom UI-Thread joinen. Unter NAudio 2 hat `Dispose` nicht gejoint;
dieselben zwei Zeilen waren vor der Migration harmlos.

**`WithLowLatency(true)` heißt REQUIRED, nicht „gerne".** IAudioClient3-Low-Latency verlangt Shared
Mode, Event-Sync, **kein Loopback** und ein Aufnahmeformat identisch zum Mix-Format des Geräts. Ein
Loopback-Caster verletzt zwei dieser Bedingungen prinzipiell. Angefordert = Ausnahme bei jedem Start =
Stille auf allen Lautsprechern. (Commit `d0e2cda`)

**Eine einzelne App aufnehmen geht nur mit `BuildAsync`.** `WithProcessLoopback` verträgt weder `Build()`
noch `WithDevice`. Gebraucht wird der älteste Prozess gleichen Namens, denn Browser und viele Player
spielen aus einem Kindprozess, und `IncludeTargetProcessTree` folgt nur nach unten.

**Läuft die gewählte App nicht, darf nicht der ganze PC einspringen.** Sonst landen Hinweistöne im
Wohnzimmer. KlangHub schickt stattdessen Stille in Echtzeit. Sie muss echt fließen: Ohne Daten brechen die
Lautsprecher die Verbindung ab. Alle 15 Sekunden wird nach der App gesehen.

**Ein Ersatzausgang ist nur geliehen.** Verschwindet der gewählte Ausgang, nimmt die Aufnahme den
Windows-Standard, nie ein Mikrofon. Ist der gewählte Ausgang wieder da, muss sie zurückwechseln, sonst bleibt
sie unbemerkt am falschen Gerät. Höchstens fünf Rückwechsel, damit ein flackernder Ausgang keine Schleife
auslöst. (`CaptureOrderTests`)

**Die Sperre beim Handy-Code braucht zwei Grenzen.** Nur je Adresse gezählt, kann ein Gerät mit vielen Adressen
weiterraten. Nur gemeinsam gezählt, sperrt ein Gast alle aus. Deshalb: fünf Versuche je Adresse mit wachsender
Pause, und nach zwanzig falschen Codes insgesamt ein neuer Code und dreißig Sekunden Ruhe. (`PhoneServerTests`)

**Der PC als Raum darf nie auf dem Gerät spielen, das aufgenommen wird.** Das wäre eine Rückkopplung.
`ComfortService.PcRoomIsCaptured` sperrt genau diesen Fall; bei der Aufnahme einer einzelnen App ist jeder
Ausgang erlaubt.

## Sperren und Fenster

**Nie ins Fenster rufen, solange eine eigene Sperre gehalten wird.** `Devices.OnDeviceAvailable` hielt
`lock(deviceList)`, während `MainForm.AddDevice` per `Invoke` auf den UI-Thread wartete. Meldete Windows
in genau diesem Moment einen Titel (SMTC), lief dessen Fortsetzung auf dem UI-Thread und wollte über
`SendStageUpdate` dieselbe Sperre. Beide warteten für immer aufeinander.

*Symptom:* KlangHub startet, das Fenster friert ein, keine Geräte, kein „Stream format set" im
Protokoll; die letzte Zeile vom UI-Thread beginnt mit `stage:`. Nur, wenn ein anderes Programm als
Clementine Musik an Windows meldet — deshalb sah es nach Zufall aus.
*Lösung:* Unter der Sperre wird nur die Liste geändert, Rückrufe kommen danach; alle Schleifen laufen
über eine Kopie (`Devices.Snapshot`). `SystemMediaControlsSource` startet im Thread-Pool, damit seine
Fortsetzungen nicht auf dem UI-Thread landen. Dieselbe Falle steckte in `LoopbackCaptureEngine`
(`startSync` und `DevicesChanged`). Festgehalten in `DevicesDeadlockTests` und
`LoopbackCaptureEngineLockTests`.

## Geräteerkennung (mDNS)

**`ServiceBrowser` muss am Leben gehalten werden.** `MdnsSearch` legte die Browser als lokale
Variablen an und kehrte zurück; danach referenzierte sie nichts mehr. Das funktionierte nur, solange
die Bibliothek sie intern rootete — Tmds.MDns 0.9.1 („robustness improvements to the root timer to
prevent garbage collection") hat genau das geändert.

*Symptom:* „Suche nach Geräten…" für immer, keine Kacheln, nichts im Protokoll.
*Lösung:* Die Browser leben in einem Feld (`DiscoverDevices.browsers`), wie `MdnsDiscovery` es auf der
anderen Seite der App immer schon getan hat. (Commit `b4ba035`)

**Die Platzhalter-MAC `00:00:00:00:00:00` ist keine Identität — und das muss an zwei Stellen gelten.**
Fernseher und manche Lautsprecher melden in `eureka_info` eine MAC aus lauter Nullen. Wer danach
zusammenfasst, klebt fremde Geräte zu einer Kachel zusammen. Nötig war es sowohl in `Devices.GetDevice`
(die Liste fasst nur bei *echten* MACs nach MAC zusammen, sonst nach Endpunkt) als auch in
`ChromecastDeviceId.From` (die Sitzungs-Kennung fällt bei Platzhalter-MAC auf `IP:Port` zurück). Nur eine
der beiden Stellen zu reparieren sieht aus, als wäre es behoben, und ist es nicht.

*Nachtrag:* Der Endpunkt muss **IP und Port** umfassen, nicht nur die IP. Hostet ein Lautsprecher die
Multiroom-Gruppe, dann bedient dieselbe IPv4 sowohl seinen eigenen Empfänger auf `:8009` als auch den
Gruppenleiter auf einem anderen Port — bei Dedup nach IP allein verschwindet der Lautsprecher hinter
seiner eigenen Gruppe (im Protokoll sichtbar als `Discovered device: …` ohne folgendes `Device added:`).

**Ein Gerät, das per DHCP die Adresse wechselt, hinterlässt sonst eine Zombie-Kachel.** Die alte Kachel
bleibt stehen, versucht endlos zu verbinden und blockiert dabei in Zeitüberschreitungen, während daneben
eine zweite Kachel für dieselbe Hardware auftaucht. Der Abgleich läuft über die stabile mDNS-`id=` —
die ging an der `eureka_info`-Grenze verloren und wird jetzt durchgereicht. Zwei Feinheiten gehören dazu:
Eine Ankündigung *ohne* `id=` darf die gemerkte Kennung nicht leeren, und wiederholte Verbindungsfehler
werden zunehmend langsamer nachgefasst (15 → 30 → 60 s), damit ein unerreichbares Gerät das Protokoll
nicht zumüllt.

**Ein Gerät kann seinen Cast-Dienst zeitweise nur über IPv6 ankündigen.** Dann fehlt die IPv4, über die
allein gestreamt wird, und das Gerät verschwindet — obwohl es dieselbe Hardware ist, die Minuten vorher
noch da war. `Ipv4Recovery` merkt sich pro Gerät die IPv4 zu seiner mDNS-`id=` *und* zu jedem IPv6-Host,
der zusammen mit ihr angekündigt wurde (mit begrenzter Haltbarkeit, sonst zeigt der Eintrag nach einem
DHCP-Wechsel ins Leere). Eine reine IPv6-Ankündigung wird darüber wieder auf eine brauchbare IPv4
zurückgeführt. Eine rohe IPv6-Adresse darf **nie** in die Geräteliste wandern: Sie zerlegt die
`eureka_info`-URL, den TLS-Verbindungsaufbau und erzeugt eine Kachel, die sich mit nichts zusammenfassen
lässt. Entweder eine IPv4 wird gefunden, oder die Ankündigung wird übersprungen.

## Cast-Wiedergabe

**`detailedErrorCode: 102` ist kein Netzwerkfehler, sondern der Speicher des Empfängers.** Gemessen an
echter Hardware: Ein kleiner Lautsprecher nahm hochauflösendes, **unkomprimiertes** LPCM an, spielte
etwa eine Minute und warf dann `ERROR 102`, gefolgt von `IDLE(ERROR)` — die App verband neu, lud neu, und
das Spiel begann von vorn. Der Default Media Receiver lässt seinen Puffer nicht einstellen, der einzige
Hebel ist also die Datenrate. Zwei Maßnahmen: Aufnahme auf **48 kHz** deckeln (Cast-Empfänger mischen
ohnehin auf 48 kHz, höher aufgenommenes wird nur wieder heruntergerechnet — halbiert die Rate ohne
hörbaren Verlust) und ein großzügiges Empfänger-Polster. Wer HiFi ohne Risiko will, nimmt ein
komprimiert-verlustfreies Format statt mehr Bits.

**Der kleine Lautsprecher wirft `102` auch bei FLAC, etwa einmal pro Stunde.** Ausgewertet über
siebeneinhalb Wochen Protokoll: 281 Fehler, davon 279 beim Enchant (rund 0,9 je Spielstunde) und je einer
bei zwei Verbindungen der Soundbar. In 280 Fällen lief der Versand in den dreißig Sekunden davor ohne
Stocken, das Netz scheidet also aus. Widerlegt sind außerdem zwei naheliegende Erklärungen: Der Encoder
schreibt keine kaputten Rahmen (dreißig Minuten 24-Bit-FLAC, von ffmpeg mit strenger Prüfung bitgenau
zurückgelesen), und der fehlende `fLaC`-Kopf bei später zugeschalteten Geräten ist es auch nicht (mit Kopf
0,85, ohne 1,01 Fehler je Stunde). Offen ist, ob eine geringere Datenrate hilft; gemessen wurde bisher nur
FLAC mit 24 Bit. KlangHub kann den Fehler nicht verhindern, nur schnell darüber hinwegkommen.

**Ein Fernseher am HDMI-Ausgang reißt beim Aufwachen die Aufnahme ab.** Startet die Wiedergabe auf dem
Fernseher, meldet Windows seine Audiogeräte ab und wieder an, auch wenn die Musik über einen anderen Ausgang
läuft. Im Protokoll standen dadurch sechs Sekunden ohne Ton: Neu gestartet wurde nur alle 15 Sekunden, und die
Stille dazwischen kam in Portionen von einer Sekunde je fünf. Die Lautsprecher fielen zurück und wurden
grundlos neu geladen. Jetzt beginnt der Neustart nach 250 ms und wird wiederholt, und nach einer halben Sekunde
ohne Aufnahme läuft Stille im Takt der Uhr weiter. Die Zeitachse darf nie stehen bleiben, sonst stimmen auch
die Positionen aller Räume nicht mehr. (`CaptureGapTests`)

**Ein `CLOSE` gehört nicht immer zum aktuellen Player.** Der alte Player verabschiedet sich oft erst, wenn der
neue schon startet. Wer darauf den Zustand auf `Closed` setzt, verwirft die Antwort auf den eigenen Start: Der
Lautsprecher zeigt KlangHub und bleibt stumm. Während eines Starts und von fremden Absendern wird `CLOSE`
deshalb übergangen. Umgekehrt beendet ein Bühnen-Titel an ein Gerät ohne laufenden Player dessen Verbindung;
ein `RECEIVER_STATUS` ohne `applications` heißt also, dass dort keine Bühne mehr ist. (`ResumeOverlapTests`)

**Das Ende der alten Verbindung darf die neue nicht schließen.** Der Lese-Rückruf der alten Verbindung kam nach
dem Neuaufbau an, las auf der neuen weiter und schloss sie bei einem Fehler. Er prüft jetzt, ob sein Strom noch
der aktuelle ist. (`StaleReadTests`)

**Frisch gestartete Lautsprecher sind noch nicht messbar.** In den ersten Sekunden kommt die Position nicht
gleichmäßig voran. Zehn Korrekturen in dreißig Sekunden waren die Folge. Ein Raum gilt erst als messbar, wenn
seine letzten vier Antworten höchstens 0,15 s auseinanderliegen, spätestens nach zwölf Antworten.
(`PlaybackAnchorTests`)

**Zwei Wiederverbindungen dürfen nie übereinander laufen.** Aus vier Sekunden Pause wurden in 13 von 281
Fällen eine bis drei Minuten. Zwei Ursachen griffen ineinander. Die Statusabfrage merkte sich vor ihrer
Wartezeit nur den *Zustand* `Idle` und verglich ihn danach wieder; hatte das Gerät inzwischen neu geladen,
stand es ebenfalls kurz auf `Idle`, und die Abfrage riss die frische Wiedergabe ab. Deshalb zählt
`loadCount` die Ladevorgänge mit, und jeder Weg zu `ResumePlaying` geht durch dasselbe `ReconnectGate`.
Danach sperrte sich KlangHub selbst aus: Es startet nur, wenn der Statustext leer ist oder „KlangHub"
enthält, damit es keine fremde Wiedergabe verdrängt. Seit der Songtitel übertragen wird, steht dort aber
„Casting: <Titel>" aus der **eigenen** Sitzung. Erkannt wird die eigene Sitzung jetzt an ihrer `sessionId`,
nicht am Text. (`ResumeOverlapTests`)

**`mediaSessionId` muss aus jedem `MEDIA_STATUS` neu gelesen werden.** Eine einmal gemerkte Kennung ist
nach jedem Neuladen falsch, und Steuerbefehle laufen dann ins Leere.

## Formate und Encoder

**Ein selbstbeschreibendes Format verträgt keinen vorangestellten Header.** MP3 und FLAC bringen ihren
eigenen Kopf mit (MPEG-Frame-Header bzw. `fLaC` + STREAMINFO); nur rohes LPCM braucht einen
RIFF/WAVE-Header. Als vor *jedem* Nicht-WAV-Stream noch ein handgeschriebener „MP3-Header" stand — der
zudem jedes Bit als ganzes Byte schrieb —, mussten die Decoder ihn erst überspringen: Knacken, Aussetzer
oder Verweigerung, je nach Gerät. Das Muster ist unverwechselbar: **alle WAV-Modi laufen, FLAC und beide
MP3-Stufen zicken.** Heute entscheidet `AudioHeader.GetStreamHeader` an einer einzigen Stelle, was
vorangestellt wird.

**Die Startschwelle muss mit der echten Byte-Rate rechnen.** Der erste Bytesatz geht erst raus, wenn der
Puffer gefüllt ist. Wurde diese Schwelle mit einer geratenen Konstante gerechnet, die nur für ein Format
stimmte, wartete der Empfänger bei den anderen ein Vielfaches der eingestellten Sekunden — und lud
zwei-, dreimal neu, bevor überhaupt Ton kam. `StreamRate` liefert die tatsächliche Rate je Format, und
die Wartezeit ist zusätzlich hart gedeckelt: Ein Polster ist gut, aber nicht um den Preis eines
Empfängers, der nie startet.

**`streamType` ist `LIVE`, nicht `BUFFERED`.** Der Stream ist eine endlose Aufnahme ohne Dauer und ohne
Sprungziel. Als `BUFFERED` deklariert hält der Empfänger ihn für eine Datei, zeigt einen
Fortschrittsbalken, der sich nie füllen kann, und darf Bereiche anfordern, die es nicht gibt.

**Ein FLAC-Encoder schreibt seinen Kopf nur einmal — wenn man ihn nicht zurückspulen lässt.** `FlakeWriter`
korrigiert STREAMINFO nachträglich, *falls* der Ausgabestrom `CanSeek` meldet. Für einen endlosen
Live-Stream ist genau das falsch. Ein weiterreichender Strom mit `CanSeek == false` liefert stattdessen
einen fortlaufenden, in sich gültigen FLAC-Strom mit `total_samples = 0`. Ein Datei-Decoder lehnt so
etwas ab, ein Streaming-Empfänger nicht — beim Testen also nicht am Datei-Decoder verzweifeln.

**Kein `ArrayPool` für Audio-Frames.** `PcmTimeline` hält die Referenz auf das Frame-Array in einer
rollenden Historie. Ein zurückgegebener Puffer würde diese Historie überschreiben, während sie noch
gelesen wird. Frisches Array je Frame ist hier keine Nachlässigkeit, sondern Voraussetzung; ein echter
Pool bräuchte erst eine andere Eigentümer-Regelung.

**WASAPI im Shared Mode wandelt die Bittiefe wirklich.** Die Sorge, eine angeforderte Bittiefe liefere
nur umetikettierten Float-Mix, ließ sich messen und widerlegen: Die Byte-Mengen skalieren mit der
Bittiefe. Vor der nächsten Vermutung über den Aufnahmepfad lohnt sich dieselbe Messung.

**Ein FLAC-Strom verträgt keinen Wechsel des Encoders.** Nach einem Formatwechsel oder Neuladen braucht der
Raum einen neuen Strom mit neuem Kopf. Deshalb gehört der Encoder zum `RoomFeed` und nicht zur Aufnahme.

## Szenen, Sleeptimer und Handy

**Ausblenden muss früher anfangen als gedacht.** Was jetzt aufgenommen wird, ist erst nach dem Startpuffer zu
hören. `SleepPlan` zieht diese Zeit ab, sonst stoppt die Musik mitten im Ausblenden.

**Ein PC, der aus dem Ruhezustand kommt, darf den Wecker von heute Morgen nicht nachholen.** `ScenePlan.Due`
kennt nur Termine der letzten fünf Minuten.

**Eine Szene stellt immer zuerst die Lautstärke und startet dann.** Umgekehrt spielt der Raum für einen Moment
so laut wie beim letzten Mal.

**Die Handy-Seite spricht HTTP.** Ein selbst ausgestelltes Zertifikat zeigt auf jedem Handy eine
Warnseite, und die Krypto-Funktionen des Browsers gibt es ohne HTTPS nicht. Wer das Heimnetz mitliest,
kann das Zugangs-Token also abgreifen und Räume starten, stoppen und bis zur Obergrenze lauter stellen, mehr nicht.
Dafür ist die Seite ab Werk aus, der Code gilt nur, solange der PC ihn zeigt, fünf falsche Versuche
sperren dieses eine Gerät mit wachsender Pause, und Anfragen von außerhalb oder unter fremdem Namen (DNS-Rebinding) werden
abgewiesen. Code und Token stehen in Kopfzeilen, weil `HttpRequestIntake` keinen Rumpf liest.

## Cast-Drahtformat (Protobuf)

**proto3 schreibt Default-Werte nicht.** `protocol_version` (CASTV2_1_0 = 0) und `payload_type`
(STRING = 0) sind beide 0 und wären aus jeder Nachricht verschwunden, während der Receiver sie
verlangt. Deshalb ist in `CastChannel.proto` **jedes** Feld `optional` — das stellt explizite Präsenz
wieder her. `CastWireFormatTests` hält das fest. (Commit `c3adda6`)

## Fenster und Icon

**Ein rohes `WM_CLOSE` ist nicht der X-Klick.** WinForms setzt `CloseReason.UserClosing` nur bei
`WM_SYSCOMMAND` mit `SC_CLOSE` (`0x0112` / `0xF060`). Ein per `PostMessage` geschicktes `WM_CLOSE`
liefert `CloseReason.None`, läuft also in den Else-Zweig und beendet die App — der Tray-Zweig ist so
nicht testbar.

**Jeder `dotnet publish` erzeugt eine neue Settings-Identität.** Die Einstellungen liegen unter
`%LOCALAPPDATA%\KlangHub\KlangHub_Url_<hash>\<version>\user.config`, und der Hash wechselt mit jedem
Publish. Ein frisch veröffentlichter Build startet daher mit Standardwerten (u. a.
`MinimizeToTray = false`) und nicht mit den Einstellungen, die man zu testen glaubt.

**Ein Icon skaliert nicht von 256 auf 16.** Die `.ico` war ein einziges 256-px-Motiv, auf jede Größe
heruntergerechnet; bei 16 und 20 px — den Größen für Task-Manager, Taskleiste und Infobereich —
verschwammen die drei konzentrischen Ringe zu einem dunklen Quadrat. `tools/make-app-icon.ps1` zeichnet
jede Größe eigenständig (unter 48 px ein kräftiger Ring statt drei) und schreibt die kleinen Größen als
DIB, nur 128/256 als PNG. Prüfen lässt sich das Ergebnis über den Shell-eigenen Pfad (`SHGetFileInfo`,
`ExtractIconEx`) gegen die gebaute `.exe`, nicht am Quellbild. (Commit `7aef28c`)

**Die Version ging rückwärts, die Einstellungen dürfen es nicht.** Lokal lief schon 0.0.4, öffentlich folgt
auf 0.0.1 die 0.0.2. `Settings.Upgrade()` übernimmt nur aus *älteren* Versionen. `SettingsAdoption` kopiert
deshalb einmalig die zuletzt geschriebene `user.config` und legt eine vorhandene als `.before` daneben.

**Ein Tray-Symbol landet unter Windows 11 im Überlauf.** Mit `MinimizeToTray` versteckt das X nur das
Fenster; die App scheint dann verschwunden. Ein Ballon sagt einmal pro Programmlauf, wohin sie ging.
(Commit `7f5e445`)

## Diagnose-Werkzeug

`dotnet-stack` (ein .NET-Global-Tool, `dotnet tool install -g dotnet-stack`) war das Mittel, mit dem der
Start-Deadlock in einem Zug gefunden wurde:

```
dotnet-stack report -p <pid>
```

Bei „die App hängt" lohnt sich das vor jeder Vermutung.

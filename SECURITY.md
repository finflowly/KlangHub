# Sicherheit

## Eine Lücke melden

Bitte **kein öffentliches Issue** eröffnen. Melde Sicherheitslücken über die GitHub Security
Advisories des Repositories:

**<https://github.com/finflowly/KlangHub/security/advisories/new>**

(Auf GitHub: Reiter *Security* → *Report a vulnerability*.) Der Bericht ist nur für die Maintainer
sichtbar, bis eine Behebung veröffentlicht ist.

Hilfreich sind: eine Beschreibung, was ein Angreifer damit erreichen kann, die Schritte zum
Nachstellen, die betroffene Version und – falls vorhanden – ein Vorschlag zur Behebung. Bitte keine
echten Adressen, Gerätelisten oder Protokolldateien mitschicken; ersetze sie durch Beispielwerte.

Eine Rückmeldung gibt es, sobald der Bericht gesichtet ist. Dies ist ein Freizeitprojekt – es gibt
keine zugesicherte Reaktionszeit und kein Bug-Bounty.

## Unterstützte Versionen

Behoben wird jeweils in der neuesten Version. Ältere Versionen erhalten keine Rückportierungen.

## Womit KlangHub im Netzwerk umgeht

Zur Einordnung, was überhaupt angreifbar ist:

- KlangHub öffnet einen **HTTP-Server im lokalen Netz**, von dem die Cast-Empfänger den Audiostrom
  abholen. Er ist unverschlüsselt und nicht authentifiziert – so verlangt es das Cast-Protokoll,
  und deshalb gehört KlangHub in ein vertrauenswürdiges Heimnetz, nicht ins offene Internet.
  Eine Anfrage darf höchstens 16 KB groß sein und muss binnen zehn Sekunden vollständig sein; wer zu
  keinem bekannten Gerät gehört, wird getrennt.
- Eine **REST-Schnittstelle** lauscht auf `127.0.0.1:27272`, nur für Programme auf demselben Rechner.
  Anfragen, die eine Webseite ausgelöst hat (fremder `Host`, `Origin` oder `Referer`, oder
  `Sec-Fetch-Site` außer `none`/`same-origin`), beantwortet sie mit `403`. Sonst könnte jede besuchte
  Seite die Lautsprecher lauter stellen.
- Die **Handy-Bedienung** ist ab Werk aus. Eingeschaltet öffnet sie Port 27273 im Heimnetz, nur für private
  Adressen. Ein Handy braucht einmal den sechsstelligen Code, der nur gilt, solange der PC ihn zeigt; fünf
  falsche Versuche sperren das jeweilige Gerät mit wachsender Pause. Danach weist es sich mit einem zufälligen Token aus, das am
  PC nur als Hash liegt. Die Seite ist unverschlüsselt: Wer das Heimnetz mitliest, kann das Token abgreifen
  und Räume, Szenen und Sleeptimer bedienen, die Lautstärke aber nur bis zur eingestellten Obergrenze.
  „Alle Handys abmelden" macht alle Token ungültig.
- Geräte werden per **mDNS** im lokalen Netz gefunden.
- Die Steuerverbindung zum Empfänger läuft über **TLS auf Port 8009**; das Gerätezertifikat wird
  dabei nicht geprüft, weil Cast-Geräte Zertifikate verwenden, die kein öffentlicher Trust Store
  kennt.
- KlangHub verlangt kein Konto und legt keine Telemetrie an.
- Läuft **Webradio ohne Cover**, fragt KlangHub MusicBrainz und das Cover Art Archive nach einem Bild und
  sendet dafür Interpret und Titel.
- Außerdem gibt es **eine** weitere Verbindung nach draußen: Beim Start fragt KlangHub
  `api.github.com/repos/finflowly/KlangHub/releases/latest` nach der neuesten Version und liest daraus
  nur `tag_name` und `html_url`. Gesendet wird dabei nichts außer dem, was jede HTTPS-Anfrage mit sich
  bringt — die IP-Adresse des Rechners und ein fester User-Agent (`finflowly/KlangHub`). Windows-
  Anmeldedaten werden ausdrücklich nicht angeboten. Abschalten lässt sich die Abfrage derzeit nicht.
- Ist eine Cast-App-ID eingetragen, lädt außerdem das **Cast-Gerät** (nicht KlangHub) die
  Receiver-Seite und Googles CAF-SDK aus dem Internet. Ohne App-ID entfällt das.

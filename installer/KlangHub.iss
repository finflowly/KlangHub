
#define AppName        "KlangHub"
#define AppVersion     "0.0.3"
#define AppPublisher   "Neo & Trinity"
#define AppExe         "KlangHub.exe"
#define SourceDir      "..\publish\KlangHub-0.0.3-win-x64"

[Setup]
AppId={{7C2F4E11-9A63-4D8B-B0F2-3E5A1C6D8B44}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion=0.0.3.0
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} {#AppVersion}
OutputDir=..\dist
OutputBaseFilename=KlangHub-{#AppVersion}-Setup
SetupIconFile=..\Source\KlangHub\KlangHub.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
WizardSizePercent=120
DisableProgramGroupPage=yes
DisableWelcomePage=no
WizardImageFile=wizard-large.bmp,wizard-large-125.bmp,wizard-large-150.bmp,wizard-large-200.bmp
WizardSmallImageFile=wizard-small.bmp,wizard-small-125.bmp,wizard-small-150.bmp,wizard-small-200.bmp
WizardImageStretch=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
CloseApplications=force
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "bg"; MessagesFile: "compiler:Languages\Bulgarian.isl"
Name: "cs"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "da"; MessagesFile: "compiler:Languages\Danish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "el"; MessagesFile: "compiler:Languages\Greek.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "et"; MessagesFile: "compiler:Languages\Estonian.isl"
Name: "fi"; MessagesFile: "compiler:Languages\Finnish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "hr"; MessagesFile: "compiler:Languages\Croatian.isl"
Name: "hu"; MessagesFile: "compiler:Languages\Hungarian.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "lt"; MessagesFile: "compiler:Languages\Lithuanian.isl"
Name: "lv"; MessagesFile: "compiler:Languages\Latvian.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "pt"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "ro"; MessagesFile: "compiler:Languages\Romanian.isl"
Name: "sk"; MessagesFile: "compiler:Languages\Slovak.isl"
Name: "sl"; MessagesFile: "compiler:Languages\Slovenian.isl"
Name: "sv"; MessagesFile: "compiler:Languages\Swedish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\docs\THIRD-PARTY-LICENSES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--lang={code:SelectedAppLanguage}"; \
  Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; \
  Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\{#AppName}"

[CustomMessages]
en.ClosingTitle=KlangHub is running
en.ClosingText=KlangHub is still running. Setup will close it now, install the update and start it again afterwards.
de.ClosingTitle=KlangHub läuft noch
de.ClosingText=KlangHub läuft noch. Setup beendet die App jetzt, installiert die Aktualisierung und startet sie danach wieder.
fr.ClosingTitle=KlangHub est en cours d’exécution
fr.ClosingText=KlangHub est encore ouvert. Le programme d’installation va le fermer, installer la mise à jour et le relancer ensuite.
es.ClosingTitle=KlangHub está en ejecución
es.ClosingText=KlangHub sigue abierto. El instalador lo cerrará ahora, instalará la actualización y volverá a abrirlo después.
it.ClosingTitle=KlangHub è in esecuzione
it.ClosingText=KlangHub è ancora aperto. L’installazione lo chiuderà ora, installerà l’aggiornamento e lo riavvierà al termine.
nl.ClosingTitle=KlangHub is nog actief
nl.ClosingText=KlangHub is nog actief. Setup sluit de app nu, installeert de update en start de app daarna opnieuw.
pt.ClosingTitle=O KlangHub está em execução
pt.ClosingText=O KlangHub ainda está aberto. A instalação vai fechá-lo, instalar a atualização e voltar a abri-lo no fim.
pl.ClosingTitle=KlangHub jest uruchomiony
pl.ClosingText=KlangHub jest nadal uruchomiony. Instalator zamknie aplikację, zainstaluje aktualizację i uruchomi ją ponownie.
sv.ClosingTitle=KlangHub körs
sv.ClosingText=KlangHub körs fortfarande. Setup stänger appen nu, installerar uppdateringen och startar den igen efteråt.
da.ClosingTitle=KlangHub kører
da.ClosingText=KlangHub kører stadig. Setup lukker appen nu, installerer opdateringen og starter den igen bagefter.
fi.ClosingTitle=KlangHub on käynnissä
fi.ClosingText=KlangHub on yhä käynnissä. Asennus sulkee sovelluksen, asentaa päivityksen ja käynnistää sen sitten uudelleen.
et.ClosingTitle=KlangHub töötab
et.ClosingText=KlangHub on veel avatud. Häälestus sulgeb rakenduse, paigaldab uuenduse ja käivitab selle seejärel uuesti.
lv.ClosingTitle=KlangHub darbojas
lv.ClosingText=KlangHub joprojām darbojas. Uzstādīšana to aizvērs, instalēs atjauninājumu un pēc tam palaidīs no jauna.
lt.ClosingTitle=„KlangHub“ veikia
lt.ClosingText=„KlangHub“ vis dar veikia. Diegimo programa uždarys programą, įdiegs naujinį ir paskui ją paleis iš naujo.
el.ClosingTitle=Το KlangHub εκτελείται
el.ClosingText=Το KlangHub εκτελείται ακόμη. Η εγκατάσταση θα το κλείσει τώρα, θα εγκαταστήσει την ενημέρωση και θα το ανοίξει ξανά.
cs.ClosingTitle=KlangHub běží
cs.ClosingText=KlangHub je stále spuštěný. Instalace aplikaci nyní zavře, nainstaluje aktualizaci a poté ji znovu spustí.
sk.ClosingTitle=KlangHub je spustený
sk.ClosingText=KlangHub je stále spustený. Inštalácia aplikáciu teraz zavrie, nainštaluje aktualizáciu a potom ju znova spustí.
sl.ClosingTitle=KlangHub se izvaja
sl.ClosingText=KlangHub še vedno teče. Namestitev bo aplikacijo zdaj zaprla, namestila posodobitev in jo nato znova zagnala.
hr.ClosingTitle=KlangHub je pokrenut
hr.ClosingText=KlangHub je još uvijek pokrenut. Instalacija će aplikaciju sada zatvoriti, instalirati ažuriranje i zatim je ponovno pokrenuti.
hu.ClosingTitle=A KlangHub fut
hu.ClosingText=A KlangHub még fut. A telepítő most bezárja az alkalmazást, telepíti a frissítést, majd újraindítja.
ro.ClosingTitle=KlangHub rulează
ro.ClosingText=KlangHub rulează încă. Programul de instalare îl va închide acum, va instala actualizarea și îl va porni din nou.
bg.ClosingTitle=KlangHub работи
bg.ClosingText=KlangHub все още работи. Инсталацията ще затвори приложението, ще инсталира обновлението и ще го стартира отново.
en.LangPageTitle=Language
en.LangPageSubtitle=Which language should KlangHub speak?
en.LangPageInfo=Choose the language for the app. You can change it any time in Settings.
de.LangPageTitle=Sprache
de.LangPageSubtitle=In welcher Sprache soll KlangHub sprechen?
de.LangPageInfo=Wähle die Sprache der App. Du kannst sie jederzeit in den Einstellungen ändern.
fr.LangPageTitle=Langue
fr.LangPageSubtitle=Dans quelle langue KlangHub doit-il parler ?
fr.LangPageInfo=Choisis la langue de l'application. Tu peux la changer à tout moment dans les réglages.
es.LangPageTitle=Idioma
es.LangPageSubtitle=¿En qué idioma debe hablar KlangHub?
es.LangPageInfo=Elige el idioma de la aplicación. Puedes cambiarlo cuando quieras en los ajustes.
it.LangPageTitle=Lingua
it.LangPageSubtitle=In che lingua deve parlare KlangHub?
it.LangPageInfo=Scegli la lingua dell'app. Puoi cambiarla quando vuoi nelle impostazioni.
nl.LangPageTitle=Taal
nl.LangPageSubtitle=In welke taal moet KlangHub spreken?
nl.LangPageInfo=Kies de taal van de app. Je kunt dit altijd wijzigen in de instellingen.
pt.LangPageTitle=Idioma
pt.LangPageSubtitle=Em que idioma deve falar o KlangHub?
pt.LangPageInfo=Escolhe o idioma da aplicação. Podes alterá-lo quando quiseres nas definições.
pl.LangPageTitle=Język
pl.LangPageSubtitle=W jakim języku ma mówić KlangHub?
pl.LangPageInfo=Wybierz język aplikacji. Można go zmienić w każdej chwili w ustawieniach.
sv.LangPageTitle=Språk
sv.LangPageSubtitle=Vilket språk ska KlangHub tala?
sv.LangPageInfo=Välj språk för appen. Du kan ändra det när som helst i inställningarna.
da.LangPageTitle=Sprog
da.LangPageSubtitle=Hvilket sprog skal KlangHub tale?
da.LangPageInfo=Vælg appens sprog. Du kan altid ændre det i indstillingerne.
fi.LangPageTitle=Kieli
fi.LangPageSubtitle=Millä kielellä KlangHub puhuu?
fi.LangPageInfo=Valitse sovelluksen kieli. Voit vaihtaa sen milloin tahansa asetuksista.
et.LangPageTitle=Keel
et.LangPageSubtitle=Mis keeles KlangHub räägib?
et.LangPageInfo=Vali rakenduse keel. Saad seda seadetes igal ajal muuta.
lv.LangPageTitle=Valoda
lv.LangPageSubtitle=Kādā valodā KlangHub runās?
lv.LangPageInfo=Izvēlies lietotnes valodu. To vari mainīt jebkurā brīdī iestatījumos.
lt.LangPageTitle=Kalba
lt.LangPageSubtitle=Kokia kalba kalbės KlangHub?
lt.LangPageInfo=Pasirink programos kalbą. Ją bet kada gali pakeisti nustatymuose.
el.LangPageTitle=Γλώσσα
el.LangPageSubtitle=Σε ποια γλώσσα θα μιλάει το KlangHub;
el.LangPageInfo=Διάλεξε τη γλώσσα της εφαρμογής. Μπορείς να την αλλάξεις όποτε θες στις ρυθμίσεις.
cs.LangPageTitle=Jazyk
cs.LangPageSubtitle=Jakým jazykem má KlangHub mluvit?
cs.LangPageInfo=Vyber jazyk aplikace. Kdykoli jej lze změnit v nastavení.
sk.LangPageTitle=Jazyk
sk.LangPageSubtitle=Akým jazykom má KlangHub hovoriť?
sk.LangPageInfo=Vyber jazyk aplikácie. Kedykoľvek ho možno zmeniť v nastaveniach.
sl.LangPageTitle=Jezik
sl.LangPageSubtitle=V katerem jeziku naj govori KlangHub?
sl.LangPageInfo=Izberi jezik aplikacije. Kadar koli ga lahko spremeniš v nastavitvah.
hr.LangPageTitle=Jezik
hr.LangPageSubtitle=Kojim jezikom neka govori KlangHub?
hr.LangPageInfo=Odaberi jezik aplikacije. Možeš ga promijeniti bilo kada u postavkama.
hu.LangPageTitle=Nyelv
hu.LangPageSubtitle=Milyen nyelven szóljon a KlangHub?
hu.LangPageInfo=Válaszd ki az alkalmazás nyelvét. Bármikor módosíthatod a beállításokban.
ro.LangPageTitle=Limbă
ro.LangPageSubtitle=În ce limbă să vorbească KlangHub?
ro.LangPageInfo=Alege limba aplicației. O poți schimba oricând în setări.
bg.LangPageTitle=Език
bg.LangPageSubtitle=На какъв език да говори KlangHub?
bg.LangPageInfo=Избери езика на приложението. Можеш да го смениш по всяко време в настройките.

[Code]

const
  clInk      = $14100E;  { #0E1014 - Pascal colours are $BBGGRR }
  clInk2     = $110D0B;  { #0B0D11 }
  clSurface  = $231B17;  { #171B23 }
  clLine     = $3D322A;  { #2A323D }
  clIvory    = $DDECF3;  { #F3ECDD }
  clSlate    = $A69A8A;  { #8A9AA6 }
  clAmber    = $5AB6E8;  { #E8B65A }

function DwmSetWindowAttribute(hwnd: HWND; attr: Integer; var value: Integer; size: Integer): Integer;
  external 'DwmSetWindowAttribute@dwmapi.dll stdcall delayload';

function SetWindowTheme(hwnd: HWND; SubAppName: WideString; SubIdList: WideString): Integer;
  external 'SetWindowTheme@uxtheme.dll stdcall delayload';

procedure DarkScrollbars(C: TWinControl);
begin
  try
    SetWindowTheme(C.Handle, 'DarkMode_Explorer', '');
  except
  end;
end;

procedure PlainTheme(C: TWinControl);
begin
  try
    SetWindowTheme(C.Handle, '', '');
  except
  end;
end;

procedure DarkenTitleBar(H: HWND);
var
  V: Integer;
begin
  try
    V := 1;                        { DWMWA_USE_IMMERSIVE_DARK_MODE }
    DwmSetWindowAttribute(H, 20, V, SizeOf(V));
    V := clInk;                    { DWMWA_CAPTION_COLOR - already $BBGGRR, which is what DWM wants }
    DwmSetWindowAttribute(H, 35, V, SizeOf(V));
    V := clIvory;                  { DWMWA_TEXT_COLOR }
    DwmSetWindowAttribute(H, 36, V, SizeOf(V));
    V := clInk;                    { DWMWA_BORDER_COLOR - caption, border and client read as one shell }
    DwmSetWindowAttribute(H, 34, V, SizeOf(V));
  except
  end;
end;

procedure ThemeControl(C: TControl);
begin
  if C is TNewStaticText then
  begin
    TNewStaticText(C).Color := clInk;
    TNewStaticText(C).Font.Color := clIvory;
  end
  else if C is TNewCheckListBox then
  begin
    TNewCheckListBox(C).Color := clInk2;
    TNewCheckListBox(C).Font.Color := clIvory;
    DarkScrollbars(TNewCheckListBox(C));
  end
  else if C is TNewMemo then
  begin
    TNewMemo(C).Color := clInk2;
    TNewMemo(C).Font.Color := clIvory;
    DarkScrollbars(TNewMemo(C));
  end
  else if C is TNewEdit then
  begin
    TNewEdit(C).Color := clInk2;
    TNewEdit(C).Font.Color := clIvory;
  end
  else if C is TNewComboBox then
  begin
    TNewComboBox(C).Color := clInk2;
    TNewComboBox(C).Font.Color := clIvory;
  end
  else if C is TNewListBox then
  begin
    TNewListBox(C).Color := clInk2;
    TNewListBox(C).Font.Color := clIvory;
    DarkScrollbars(TNewListBox(C));
  end
  else if C is TRichEditViewer then
  begin
    TRichEditViewer(C).Color := clInk2;
    DarkScrollbars(TRichEditViewer(C));
  end
  else if C is TCheckBox then
  begin
    TCheckBox(C).Color := clInk;
    TCheckBox(C).Font.Color := clIvory;
    PlainTheme(TCheckBox(C));
  end
  else if C is TRadioButton then
  begin
    TRadioButton(C).Color := clInk;
    TRadioButton(C).Font.Color := clIvory;
    PlainTheme(TRadioButton(C));
  end
  else if C is TLabel then
  begin
    TLabel(C).Color := clInk;
    TLabel(C).Font.Color := clIvory;
  end
  else if C is TPanel then
  begin
    TPanel(C).Color := clInk;
    TPanel(C).ParentBackground := False;
  end
  else if C is TNewNotebookPage then
    TNewNotebookPage(C).Color := clInk;
end;

procedure ThemeAll(Parent: TWinControl);
var
  I: Integer;
  C: TControl;
begin
  for I := 0 to Parent.ControlCount - 1 do
  begin
    C := Parent.Controls[I];
    ThemeControl(C);
    if C is TWinControl then
      ThemeAll(TWinControl(C));
  end;
end;

procedure StyleHeadings;
begin
  WizardForm.PageNameLabel.Font.Color := clIvory;
  WizardForm.PageNameLabel.Font.Size := 11;
  WizardForm.PageNameLabel.Font.Style := [fsBold];
  WizardForm.PageDescriptionLabel.Font.Color := clSlate;

  WizardForm.WelcomeLabel1.Font.Color := clIvory;
  WizardForm.WelcomeLabel1.Font.Size := 15;
  WizardForm.WelcomeLabel2.Font.Color := clSlate;
  WizardForm.FinishedHeadingLabel.Font.Color := clIvory;
  WizardForm.FinishedHeadingLabel.Font.Size := 15;
  WizardForm.FinishedLabel.Font.Color := clSlate;

  WizardForm.Bevel.Visible := False;
  WizardForm.Bevel1.Visible := False;
  WizardForm.MainPanel.Color := clInk2;
  WizardForm.InnerPage.Color := clInk;
end;

var
  LangPage: TWizardPage;
  LangCombo: TNewListBox;
  LangCodes: array[0..23] of String;

procedure BuildLanguageTable;
begin
  LangCodes[0]  := 'bg'; LangCodes[1]  := 'cs'; LangCodes[2]  := 'da'; LangCodes[3]  := 'de';
  LangCodes[4]  := 'el'; LangCodes[5]  := 'en'; LangCodes[6]  := 'es'; LangCodes[7]  := 'et';
  LangCodes[8]  := 'fi'; LangCodes[9]  := 'fr'; LangCodes[10] := 'ga'; LangCodes[11] := 'hr';
  LangCodes[12] := 'hu'; LangCodes[13] := 'it'; LangCodes[14] := 'lt'; LangCodes[15] := 'lv';
  LangCodes[16] := 'mt'; LangCodes[17] := 'nl'; LangCodes[18] := 'pl'; LangCodes[19] := 'pt';
  LangCodes[20] := 'ro'; LangCodes[21] := 'sk'; LangCodes[22] := 'sl'; LangCodes[23] := 'sv';

  LangCombo.Items.Add('Български');   LangCombo.Items.Add('Čeština');
  LangCombo.Items.Add('Dansk');       LangCombo.Items.Add('Deutsch');
  LangCombo.Items.Add('Ελληνικά');    LangCombo.Items.Add('English');
  LangCombo.Items.Add('Español');     LangCombo.Items.Add('Eesti');
  LangCombo.Items.Add('Suomi');       LangCombo.Items.Add('Français');
  LangCombo.Items.Add('Gaeilge');     LangCombo.Items.Add('Hrvatski');
  LangCombo.Items.Add('Magyar');      LangCombo.Items.Add('Italiano');
  LangCombo.Items.Add('Lietuvių');    LangCombo.Items.Add('Latviešu');
  LangCombo.Items.Add('Malti');       LangCombo.Items.Add('Nederlands');
  LangCombo.Items.Add('Polski');      LangCombo.Items.Add('Português');
  LangCombo.Items.Add('Română');      LangCombo.Items.Add('Slovenčina');
  LangCombo.Items.Add('Slovenščina'); LangCombo.Items.Add('Svenska');
end;

procedure CreateLanguagePage;
var
  Info: TNewStaticText;
  I, Sel: Integer;
begin
  LangPage := CreateCustomPage(wpWelcome, ExpandConstant('{cm:LangPageTitle}'),
                               ExpandConstant('{cm:LangPageSubtitle}'));

  Info := TNewStaticText.Create(LangPage);
  Info.Parent := LangPage.Surface;
  Info.Left := 0;
  Info.Top := 0;
  Info.Width := LangPage.SurfaceWidth;
  Info.WordWrap := True;
  Info.AutoSize := True;
  Info.Caption := ExpandConstant('{cm:LangPageInfo}');

  LangCombo := TNewListBox.Create(LangPage);
  LangCombo.Parent := LangPage.Surface;
  LangCombo.Left := 0;
  LangCombo.Top := Info.Top + Info.Height + ScaleY(18);
  LangCombo.Width := ScaleX(280);
  LangCombo.Height := LangPage.SurfaceHeight - LangCombo.Top - ScaleY(6);
  LangCombo.BorderStyle := bsNone;
  BuildLanguageTable;

  Sel := 5; { en }
  for I := 0 to 23 do
    if LangCodes[I] = ActiveLanguage then
      Sel := I;
  LangCombo.ItemIndex := Sel;
end;

function SelectedAppLanguage(Param: String): String;
begin
  if (LangCombo <> nil) and (LangCombo.ItemIndex >= 0) then
    Result := LangCodes[LangCombo.ItemIndex]
  else
    Result := ActiveLanguage;
end;

function KlangHubIsRunning: Boolean;
var
  code: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'),
                 '/C tasklist /FI "IMAGENAME eq {#AppExe}" /NH | find /I "{#AppExe}" >nul',
                 '', SW_HIDE, ewWaitUntilTerminated, code) and (code = 0);
end;

procedure CloseRunningKlangHub;
var
  code, waited: Integer;
begin
  Exec(ExpandConstant('{cmd}'), '/C taskkill /IM "{#AppExe}" >nul 2>&1', '', SW_HIDE,
       ewWaitUntilTerminated, code);

  waited := 0;
  while (waited < 5000) and KlangHubIsRunning do
  begin
    Sleep(250);
    waited := waited + 250;
  end;

  if KlangHubIsRunning then
    Exec(ExpandConstant('{cmd}'), '/C taskkill /F /IM "{#AppExe}" >nul 2>&1', '', SW_HIDE,
         ewWaitUntilTerminated, code);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpReady then
  begin
    if KlangHubIsRunning then
    begin
      MsgBox(ExpandConstant('{cm:ClosingText}'), mbInformation, MB_OK);
      CloseRunningKlangHub;
    end;
  end;
end;

procedure InitializeWizard();
begin
  WizardForm.Color := clInk;
  WizardForm.Font.Name := 'Segoe UI';
  WizardForm.Font.Color := clIvory;
  CreateLanguagePage;
  ThemeAll(WizardForm);
  StyleHeadings;
  DarkenTitleBar(WizardForm.Handle);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  ThemeAll(WizardForm);
  StyleHeadings;

  if CurPageID = wpPreparing then
  begin
    WizardForm.PreparingLabel.Font.Color := clIvory;
    WizardForm.PreparingYesRadio.Font.Color := clIvory;
    WizardForm.PreparingNoRadio.Font.Color := clIvory;
    WizardForm.PreparingYesRadio.Color := clInk;
    WizardForm.PreparingNoRadio.Color := clInk;
    PlainTheme(WizardForm.PreparingYesRadio);
    PlainTheme(WizardForm.PreparingNoRadio);
    WizardForm.PreparingMemo.Color := clInk2;
    WizardForm.PreparingMemo.Font.Color := clIvory;
    DarkScrollbars(WizardForm.PreparingMemo);
  end;
end;

procedure InitializeUninstallProgressForm();
begin
  UninstallProgressForm.Color := clInk;
  UninstallProgressForm.Font.Color := clIvory;
  ThemeAll(UninstallProgressForm);
  DarkenTitleBar(UninstallProgressForm.Handle);
end;

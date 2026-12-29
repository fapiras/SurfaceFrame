# Surface Frame 1.8.0

## Novità della 1.8.0

Controllo remoto facoltativo con [Home Assistant](docs/HomeAssistant.md), anteprima dei collage, comandi Spotify e diagnostica. Migliorati rinnovo Spotify e contrasto locale di orologio e meteo. Integrazione e vista in home-assistant/.

## Novità della 1.7.0

In **Presentazione** sono attivi per impostazione iniziale i collage e i ricordi di oggi. Le date di scatto di anni precedenti hanno precedenza nel ciclo. Per rclone la data EXIF viene appresa alla prima lettura e indicizzata in capture-dates.jsonl nel profilo Windows. La data di modifica aiuta solo a stimare gli abbinamenti e non genera anniversari.

Il collage affianca due verticali con ritaglio centrale. Priorità alla stessa giornata, poi alla stessa cartella entro sette giorni. Senza data la cartella è un indizio. Si valutano fino a 512 candidati della coda e si conservano fino a tre verticali in attesa. Le immagini singole verticali e quadrate restano facoltative. I collage si formano online, la cache offline conserva le singole foto. Non vengono modificati gli originali.

**Comandi** permette di aggiungere una stella o escludere una foto, separatamente a sinistra e a destra. In **Presentazione** si può limitare la rotazione ai preferiti o ripristinare tutte le foto escluse. Le scelte restano nel profilo locale.

**Aspetto** permette di mostrare la città vicina. Il simbolo ≈ indica la località censita più vicina entro circa 20 km, altrimenti vengono mostrate le coordinate disponibili. Nessuna richiesta esterna per la ricerca geografica. Fonte [GeoNames cities5000](https://download.geonames.org/export/dump/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Indice ridotto e ordinato per latitudine, escluse alcune località storiche e frazioni.

La prossima foto si prepara appena possibile. Se pronta, il comando la mostra direttamente con dissolvenza massima di 120 ms. Il salvataggio JPEG procede in background. Misurare sul Surface i tempi a cache fredda e durante più tocchi consecutivi.

## Novità della 1.6.1

Lettore Spotify semitrasparente con barra di avanzamento, copertina più grande e comandi touch. Casuale e Ripeti tutto agiscono solo su Spotify. Il punto verde indica lo stato restituito dal servizio. I tocchi durante la lettura dello stato vengono accodati.

## Novità della 1.6.0

- **Interfaccia** — Icona pixel art incorporata, menu e schede touch con indicatore della sezione attiva. F2 apre le impostazioni.
- **Musica** — Il lettore Bose è stato rimosso. Per visualizzare il brano in ascolto e controllare Spotify dal Surface segui la [guida Spotify](docs/Spotify.md). Il token Home Assistant serve al meteo.
- **Leggibilità** — La cornice campiona separatamente le zone dietro orario e meteo. Sceglie bianco o nero con ombra inversa tenendo conto di ritaglio, trasparenze e bande nere.
- **Rotazione** — La coda casuale evita duplicati per chiave OneDrive nel ciclo e rinvia le foto recenti quando ci sono alternative. Conserva fino a 128 impronte delle chiavi in `recent-photos.txt` nel profilo locale. La finestra è un terzo del catalogo, minimo una foto, massimo 128. Al riavvio si rimescola la coda mantenendo la memoria recente. Copie dello stesso scatto con ID diversi restano distinte. I filtri, la disponibilità delle cartelle e l’uso della cache possono ridurre il numero effettivo di scatti. Anche la cache offline rispetta la selezione casuale.
- **OneDrive** — Un errore parziale non dà più precedenza alla cache se ci sono candidati online. Dopo un errore di rete il catalogo viene ricontrollato normalmente entro 45 secondi, salvo indicazioni del servizio.
- **Risorse** — La dashboard WebView2 viene rilasciata al rientro e ricaricata alla riapertura. Il profilo conserva la sessione, mentre lo stato transitorio della pagina può andare perso. Precaricamento negli ultimi 10 secondi, pausa delle nuove rotazioni a schermo nero, riuso dei JPEG già presenti in cache e limite di circa 20 MiB per bitmap decodificata finale online. I buffer temporanei possono superarlo. Evitata la seconda bitmap quando non occorrono trasformazioni.

## Guida operativa

Cornice fotografica Windows x64 per Surface Pro 6. La presentazione legge le immagini da OneDrive personale. Un tocco apre la dashboard Home Assistant in WebView2. Il menu **Comandi**, in basso a destra, permette di aprire il desktop, cambiare modalità o gestire la presentazione.

## Primo avvio sul Surface

1. Chiudi Surface Frame se è aperto. Estrai tutto lo ZIP e apri **Avvia-Surface-Frame.cmd** dalla cartella estratta.
2. Attendi l’apertura delle impostazioni. Il launcher controlla WebView2 e lo installa se manca. Nel pacchetto con i sorgenti usa il kit .NET 10 già presente o lo scarica temporaneamente, verifica SHA-512 e compila Surface Frame. La prima preparazione richiede accesso ai server Microsoft e NuGet.
3. Per gli avvii successivi cerca **Surface Frame** nel menu Start. Il launcher installa la versione in **%LOCALAPPDATA%/SurfaceFrame/app/** e rimuove i suoi file temporanei. In caso di errore indica la causa e il percorso di **installazione.log**.

Configura OneDrive e Home Assistant nelle impostazioni. In **Sistema** puoi scegliere l’avvio automatico. Il workflow Windows x64 prepara anche un pacchetto precompilato che usa lo stesso launcher. Per una build manuale è disponibile **build.ps1**.

## Aggiornamenti dall’app

Scarica **SurfaceFrame-Setup-win-x64.zip** dalla [pagina Releases](https://github.com/fapiras/SurfaceFrame/releases), estrailo e avvia **Avvia-Surface-Frame.cmd** una volta. Dalla versione 1.2.0 il verificatore è incluso nel pacchetto.

In **Impostazioni → Sistema → Aggiornamenti** usa **Controlla aggiornamenti** e, quando disponibile, **Aggiorna e riavvia**. L’app verifica l’attestazione Sigstore del pacchetto, l’identità del repository e del workflow e la versione dell’eseguibile prima di avviarlo. Se la nuova versione non conferma l’avvio, riparte quella precedente.

Il workflow pubblica la release quando cambia la versione sul ramo `main`, dopo aver verificato i due ZIP e respinto una copia alterata. Le attestazioni vengono generate da GitHub Actions tramite OIDC. Non sono richiesti segreti di firma o accessi a GitHub sul Surface.

## OneDrive personale

1. In **Impostazioni → OneDrive**, premi **Collega OneDrive**. Nel browser seleziona l’account Microsoft personale che contiene le foto e conferma la richiesta di rclone. Surface Frame include rclone e richiede accesso in sola lettura (`Files.Read` e `offline_access` per mantenere la sessione).
2. In **Cartelle OneDrive → Sfoglia OneDrive**, apri una cartella e premi **Aggiungi questa cartella**. Puoi anche digitare un percorso come **/Foto/Cornice**. Scegli se includere le sottocartelle e premi **Salva e aggiorna**.
3. Surface Frame carica una foto alla volta in memoria e verifica che sia orizzontale. Con rclone legge gli originali fino a 48 MiB e applica il limite di decodifica di 60 MP. La compatibilità HEIC/HEIF dipende dal formato dell’originale e dal decoder. **Disconnetti OneDrive** rimuove la configurazione rclone di Surface Frame dal profilo Windows.

[Rclone e OneDrive](https://rclone.org/onedrive/) · [Licenza rclone](rclone-LICENSE.txt)

### Configurazione avanzata Microsoft Graph

Per i link di condivisione e per la configurazione esistente con un ID applicazione Microsoft, apri **Configurazione avanzata Microsoft Graph**.

La registrazione dell’applicazione in Microsoft Entra richiede un tenant in cui puoi registrare app. L’account che possiede o può accedere alle foto è l’account Microsoft personale che selezioni quando accedi da Surface Frame.

1. Usa **Apri Microsoft Entra** nelle impostazioni e vai in **App registrations → New registration**. Usa il nome **Surface Frame** e scegli il tipo di account che include sia le directory organizzative sia gli account Microsoft personali. Surface Frame usa l’autorità di accesso **consumers**.
2. In **Authentication → Add a platform → Mobile and desktop applications** aggiungi l’URI di reindirizzamento http://localhost. La configurazione usa un client pubblico e l’accesso interattivo nel browser di sistema. Lascia vuota la configurazione dei segreti applicativi.
3. In **API permissions → Add a permission → Microsoft Graph → Delegated permissions** aggiungi **Files.Read** per i percorsi delle tue cartelle. Se scegli di usare link di condivisione, aggiungi **Files.ReadWrite**. È il permesso minimo documentato da Graph per l’endpoint /shares con un account personale. Il codice utilizza richieste GET per leggere il contenuto. Il riscatto del link può associare l’accesso alla cartella all’account connesso.
4. Copia **Application (client) ID** in **Impostazioni → OneDrive**. Aggiungi un percorso come **/Foto/Cornice** oppure incolla un link di visualizzazione OneDrive personale **1drv.ms** o **onedrive.live.com**. Per usare i link, seleziona **Consenti l’accesso ai link condivisi**.
5. Scegli quali cartelle attivare e se includere le sottocartelle. Premi **Salva e accedi a Microsoft**, seleziona il tuo account personale e leggi la richiesta di consenso di Microsoft. Al termine il catalogo si aggiorna. **Salva e aggiorna** richiede una nuova lettura del catalogo.

L’app impiega i metadati Graph e le dimensioni delle anteprime per stimare l’orientamento. Il contatore distingue le immagini compatibili da quelle da verificare. Le foto selezionate vengono filtrate durante la decodifica, dopo la lettura dell’orientamento EXIF dell’originale o con l’orientamento già applicato da OneDrive all’anteprima. Per i file HEIC/HEIF viene tentata un’anteprima o una conversione in JPEG da parte di Graph. La disponibilità per singola foto dipende da OneDrive.

La modalità predefinita riempie il display con ritaglio centrato. Puoi includere foto quadrate e verticali da **Presentazione**. In **Aspetto** scegli se ritagliare le immagini a schermo intero oppure vederle per intero e se mostrare nome e data. La data usa i dati disponibili dal servizio, che può fornire la data di modifica. Durante la presentazione l’app tiene in memoria le immagini necessarie per il passaggio e la navigazione tra le foto. La cache offline, disattivabile in **Presentazione**, conserva sul PC fino a 48 copie JPEG ridotte entro 96 MiB. Le richieste HTTPS leggono i dati direttamente in RAM. Per limitare i picchi, l’anteprima usa fino a 20 MiB, l’originale fino a 48 MiB e la decodifica scarta immagini oltre 60 MP se non è utilizzabile un’anteprima più piccola.

## Home Assistant e desktop

1. In **Impostazioni → Home Assistant** inserisci l’URL completo della dashboard, copiato dalla barra del browser quando la plancia dedicata è aperta. Usa l’indirizzo finale, incluso il percorso, lo schema e l’eventuale porta.
2. Salva e tocca la cornice. Esegui una prima volta l’accesso a Home Assistant nella finestra integrata. Il profilo WebView2 conserva la sessione.
3. I tocchi, i clic, lo scorrimento e la tastiera nella dashboard rinnovano il timer. Dopo 120 secondi di inattività la cornice torna in primo piano. **Cornice** rientra subito nella presentazione.
4. Seleziona **Comandi → Desktop Windows** per accedere al desktop. Per rientrare nella presentazione, fai doppio clic sull’icona Surface Frame nell’area di notifica oppure seleziona **Torna alla cornice** dal suo menu. Il timer opera solo nella modalità Home Assistant.

**Comandi** contiene le azioni per cambiare modalità, aprire le impostazioni, minimizzare e chiudere. Nella cornice trovi anche **Foto precedente**, **Pausa presentazione** e **Foto successiva**. Home Assistant usa tutta la finestra e il browser integrato parte quando apri la dashboard.

In **Aspetto → Modalità notte** puoi programmare una fascia in cui attenuare le foto o mostrare uno schermo nero. Un tocco sullo schermo nero ripristina la cornice e il termine della fascia conclude la modalità notte. Lo schermo nero mantiene Windows e Home Assistant in esecuzione.

## Orario e meteo sulla cornice

L’orologio usa l’ora locale di Windows. In **Impostazioni → Aspetto** puoi scegliere separatamente **Mostra orario sulle foto** e **Mostra meteo sulle foto**.

Per aggiungere il meteo, trova la tua entità `weather.*` in **Strumenti per sviluppatori → Stati** in Home Assistant. Dal profilo di Home Assistant, in **Sicurezza**, crea un **token di accesso a lunga durata**. In **Surface Frame → Impostazioni → Home Assistant** inserisci il token e premi **Salva e verifica il meteo**. L’entità è facoltativa quando Home Assistant ne espone una sola. Se ce ne sono più di una, il controllo mostra gli identificativi fra cui scegliere. Mantieni l’URL della dashboard. Il token viene protetto per il tuo utente Windows ed è associato all’indirizzo di Home Assistant. Usa HTTPS se disponibile o una rete locale fidata. Il campo lasciato vuoto mantiene il token salvato per lo stesso indirizzo.

Il widget mostra temperatura e condizioni e aggiorna i dati ogni cinque minuti. Se Home Assistant non risponde, i dati vengono nascosti dopo 15 minuti senza aggiornamenti. L’orologio rimane visibile se attivato.

## Oscuramento notturno

In **Impostazioni → Sistema → Oscuramento notturno** la cornice mostra una schermata nera dalle **23:30** alle **07:00** quando è in primo piano. Entrambi gli orari sono modificabili. Puoi toccare la cornice o premere un tasto per ripristinarla prima delle 07:00.

Con questa opzione attiva, l’app chiede a Windows di mantenere il sistema e il display accesi durante l’inattività quando il Surface è collegato alla corrente. Così l’oscuramento evita di innescare Modern Standby e la VM può continuare a funzionare. Lo schermo rimane alimentato. La sospensione manuale e le azioni del coperchio o del pulsante di alimentazione seguono le impostazioni di Windows.

## Manutenzione

- **Configurazione** — %LOCALAPPDATA%\SurfaceFrame\settings.json. Il file settings.example.json contiene valori iniziali e può essere usato come esempio. Tratta i link di condivisione come dati riservati quando copi quella configurazione.
- **Sessioni** — La cartella auth contiene la cache MSAL protetta per l’utente Windows. La cartella home-assistant contiene il profilo WebView2, con la sua sessione e la normale cache web della dashboard. Usa **Disconnetti Microsoft** per rimuovere la sessione Microsoft dell’app.
- **Diagnostica** — **Sistema → Apri il log**. Il registro riporta eventi, tipologie e codici di errore, ruota a circa 512 KiB e conserva una generazione precedente.
- **Aggiornamento** — Chiudi Surface Frame dal menu di notifica e sostituisci l’intera cartella dell’applicazione. Se cambi percorso, disattiva e riattiva l’avvio automatico in Impostazioni.
- **Rimozione** — Disattiva l’avvio automatico, chiudi Surface Frame e rimuovi la cartella dell’app. Il profilo locale rimane disponibile per una reinstallazione. Rimuovilo separatamente se vuoi cancellare configurazione e sessioni.

## Verifiche storiche della guida originale

| Verifica | Esito |
| --- | --- |
| Core compilato con Roslyn su Windows | Superato con requisiti e impostazioni, 40 cicli casuali, aggiunta e rimozione di foto |
| Graph simulato con risposte HTTP in memoria | Superato per percorsi e link, paginazione, ricorsione, redirect e assenza del token OAuth sul CDN |
| Markup WPF e risorse | Caricati i modelli di entrambe le finestre con il parser WPF. Verificati i nomi dei gestori degli eventi |
| Autenticazione MSAL | Compilato il modulo con gli assembly MSAL 4.73.1 disponibili localmente. Accesso reale e build con le dipendenze di progetto da verificare |
| Launcher a un clic | Verificati struttura dello ZIP e riferimenti dei file. Esecuzione su Windows ancora da verificare |
| Build completa ed eseguibile x64 | Compilato e pubblicato il runtime autonomo 1.0.2 per Windows x64 con .NET 10.0.404 |
| Firma e orientamento EXIF in 1.0.2 | Verificati manifesto valido, firma o hash alterati, versione errata e immagini JPG/PNG/WebP con e senza rotazione. Per le prove su Linux è stata usata una controparte di test per il solo oggetto immagine WPF |
| Aggiornamento e ripristino sul Surface | Da collaudare su Windows dopo la configurazione del canale GitHub e la pubblicazione di una versione successiva |
| EXIF, touch, installazione e prova prolungata | La suite include fixture JPG, PNG e WebP. La sua esecuzione, il test su OneDrive reale e la prova end-to-end sul Surface sono ancora da eseguire |

Per il collaudo finale, usa una cartella con almeno due orizzontali, una verticale, una quadrata e una ruotata via EXIF. Verifica la rotazione e poi esegui il percorso **foto → dashboard → desktop → area di notifica → cornice**. Controlla che l’uso della plancia rinnovi i 120 secondi e che dal desktop il ritorno sia manuale. Prova una temporanea disconnessione di rete e una sessione di alcune ore. Controlla anche un intervallo della modalità notte a cavallo di mezzanotte.

## Riferimenti

- [Graph: accesso agli elementi condivisi](https://learn.microsoft.com/graph/api/shares-get)
- [Graph: elenco della cartella](https://learn.microsoft.com/graph/api/driveitem-list-children)
- [Graph: dimensioni e orientamento](https://learn.microsoft.com/graph/api/resources/photo)
- [Graph: anteprime, originali e conversione](https://learn.microsoft.com/graph/api/driveitem-list-thumbnails) · [Download](https://learn.microsoft.com/graph/api/driveitem-get-content) · [Conversione](https://learn.microsoft.com/graph/api/driveitem-get-content-format)
- [Microsoft Entra: registrazione applicazione](https://learn.microsoft.com/entra/identity-platform/quickstart-register-app) · [URI desktop](https://learn.microsoft.com/entra/msal/dotnet/how-to/default-reply-uri)
- [MSAL: conservazione dei token](https://learn.microsoft.com/entra/msal/dotnet/how-to/token-cache-serialization)
- [WebView2 in WPF](https://learn.microsoft.com/microsoft-edge/webview2/platforms/wpf)

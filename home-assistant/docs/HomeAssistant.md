# Surface Frame 1.8.0 e Home Assistant

## Installazione
1. Conservare un backup della configurazione HA e un export YAML aggiornato della plancia FP – iPhone. Copiare custom_components/surface_frame dal pacchetto HA in config/custom_components/surface_frame. Riavviare Home Assistant e aggiungere Surface Frame da Impostazioni → Dispositivi e servizi.
2. Sul Surface aprire Impostazioni → Home Assistant. Verificare URL della plancia e token a lunga durata di un amministratore. Il token è quello del meteo, protetto localmente per l’utente Windows. Usare HTTPS con certificato valido. Con HTTP la connessione non è cifrata. Non inserire il token nel file YAML.
3. Attivare Controlla Surface Frame da Home Assistant, salvare e chiudere le impostazioni. Verificare che Online sia attivo e che i nomi delle entità corrispondano alla vista. È prevista una sola cornice.
4. Aggiungere solo la vista dashboard/surface-frame-view.yaml alla plancia corrente. In alternativa usare prepara_vista.py con un export recente e controllare il confronto prima di importare. Conservare l’originale per il ripristino.

## Funzionamento
La cornice apre una connessione uscente a /api/websocket. Trasmette l’immagine corrente e la copertina JPEG fino a 800 pixel sul lato lungo al cambio, senza catturare il desktop. La foto può restare disponibile anche durante l’oscuramento. Nomi, date, luogo se abilitato, brani e diagnostica sono accessibili agli utenti HA autorizzati e possono comparire nello storico. Le immagini del componente restano in memoria. Disattivare il controllo remoto per interrompere la condivisione.

La presentazione si controlla in modalità frame. La modalità home apre la plancia, desktop è di sola lettura. Chiudere le impostazioni prima di usare i comandi. Escludere una foto la nasconde dalla presentazione e conserva il file. La luminosità è il valore manuale richiesto. L’oscuramento mostra nero e lascia Windows operativo. Spotify verifica ritenta la connessione con la sessione salvata, un nuovo consenso richiede il Surface.

## Collaudo e ripristino
Controllare foto singola e collage, avanti/indietro e pausa, stato dopo perdita rete e ripresa, Spotify dopo la notte, luminosità e orari. Il comando è confermato dallo stato successivo. In caso di problemi disattivare il controllo remoto, ripristinare l’export della plancia e rimuovere l’integrazione da Dispositivi e servizi.

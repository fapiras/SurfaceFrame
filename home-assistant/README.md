# Surface Frame per Home Assistant

Integrazione personalizzata locale. Copiare custom_components/surface_frame nella cartella config/custom_components/surface_frame di Home Assistant, riavviare Home Assistant e aggiungere Surface Frame da Dispositivi e servizi. Operazioni sul server da eseguire solo dopo autorizzazione.

Surface Frame 1.8.0 apre una connessione WebSocket a Home Assistant con token long-lived già configurato. Serve un utente amministratore per registrare lo stato e ricevere comandi, le entità sono fruibili secondo i normali permessi Home Assistant. La connessione è cifrata se si usa wss/HTTPS. Le immagini restano in memoria e vengono cancellate alla disconnessione. Le entità esprimono lo stato ricevuto, la disponibilità segue la connessione. I comandi sono inoltrati senza attestare l'esecuzione.

Sono necessarie verifiche reali di installazione, disconnessione, anteprime, versioni Home Assistant e operazioni sulla macchina prima del rilascio.

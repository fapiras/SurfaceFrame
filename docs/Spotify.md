# Spotify · configurazione della 1.6.0

1. Apri la [dashboard Spotify for Developers](https://developer.spotify.com/dashboard) e seleziona o registra un’app con Web API. In modalità sviluppo serve un account Premium abilitato.
2. Registra esattamente `http://127.0.0.1:55431/callback` come Redirect URI. Salva. Copia il **Client ID**, lasciando il Client Secret sul portale.
3. In **Impostazioni → Spotify** inserisci il Client ID, seleziona la visualizzazione del lettore e premi **Salva e collega Spotify**. Completa l’accesso nel browser sullo stesso PC entro tre minuti.
4. Avvia un brano dall’iPhone con lo stesso account, torna alla cornice e attendi circa otto secondi. Prova cambio traccia, pausa e ripresa. Dopo una pausa il lettore resta disponibile per 15 secondi. Controlla la riconnessione al riavvio.
5. Con **Disconnetti** rimuovi la sessione locale. Per revocare il consenso usa la pagina delle app del tuo account Spotify.

Il client usa OAuth PKCE con controllo dello stato, permessi `user-read-playback-state` e `user-modify-playback-state`. Il token di rinnovo è protetto con DPAPI per l’utente Windows in `%LOCALAPPDATA%/SurfaceFrame/auth/spotify.bin`. La dashboard Home Assistant è indipendente. La presentazione fotografica mantiene il proprio timer, senza sincronizzazione audio.

Il lettore mostra le tracce musicali, esclude podcast e pubblicità. In caso di problemi controlla l’account autorizzato, il dispositivo attivo, la corrispondenza dell’URI e la disponibilità della porta 55431. Il test locale copre il ritorno simulato dal browser e la visibilità del pannello. L’accesso reale, il rinnovo e i comandi su dispositivo rimangono da collaudare.

Riferimenti

- [Autorizzazione PKCE](https://developer.spotify.com/documentation/web-api/concepts/authorization-code-pkce-flow)
- [Stato della riproduzione](https://developer.spotify.com/documentation/web-api/reference/get-information-about-the-users-current-playback)
- [Regole della modalità sviluppo](https://developer.spotify.com/blog/2026-02-06-update-on-developer-access-and-platform-security)

## 1.6.2 · verifica dopo la notte

La 1.6.1 ha mostrato un errore generico al mattino. Causa non identificata. La correzione locale anticipa il controllo al risveglio rispettando il limite Spotify, imposta un timeout di 20 secondi e ricarica la sessione salvata dopo un rifiuto 401. In caso di errore annotare lo stato in Impostazioni → Spotify e l’ora, poi consultare Sistema → Apri il log. Verificare su dispositivo dopo una notte e dopo una perdita di rete.

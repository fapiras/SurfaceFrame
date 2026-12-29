# Vista Surface Frame

La vista è una proposta basata su Backup-plance/Iphone.yaml, una copia locale che può differire dalla plancia attiva. Le entità hanno ID suggeriti e vanno verificati nel registro entità dopo la configurazione dell'integrazione.

Per preparare una copia da un export YAML aggiornato usare Python 3 con PyYAML:

    python prepara_vista.py percorso/export.yaml percorso/export-con-surface.yaml

Lo script non modifica il file di partenza e non sovrascrive destinazioni esistenti. Rifiuta una vista con path surface-frame già presente e verifica che le viste precedenti restino invariate.

Prima di importare o applicare modifiche alla dashboard attiva conservare un export attuale e verificare la configurazione e gli ID assegnati. Per ripristinare, riutilizzare l'export attuale conservato prima della modifica. La preparazione locale non ha modificato Home Assistant.

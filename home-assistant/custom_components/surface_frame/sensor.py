from homeassistant.components.sensor import SensorEntity
from . import DOMAIN
from .entity import FrameEntity

ITEMS = [
("version","Versione",None),("photo_name","Foto",None),("photo_date","Data foto",None),
("photo_location","Luogo",None),("catalog_count","Catalogo",None),("onedrive_status","OneDrive",None),
("spotify_status","Spotify",None),("spotify_title","Brano",None),("spotify_artist","Artista",None),
("app_ram_mb","RAM app","MB"),("system_ram_free_mb","RAM disponibile","MB"),("system_ram_total_mb","RAM totale","MB"),
("cpu_percent","CPU","%"),("disk_free_gb","Spazio libero","GB"),("battery_percent","Batteria","%"),
("uptime_seconds","Uptime","s"),("last_error","Ultimo errore",None)]

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameSensor(hass.data[DOMAIN], *item) for item in ITEMS])

class FrameSensor(FrameEntity, SensorEntity):
    def __init__(self, hub, key, name, unit):
        super().__init__(hub,key,name)
        self._attr_native_unit_of_measurement = unit
    @property
    def native_value(self):
        return self.hub.state.get(self.key)

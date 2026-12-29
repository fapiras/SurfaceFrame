from homeassistant.components.button import ButtonEntity
from . import DOMAIN
from .entity import FrameEntity

ITEMS = [("next","Successiva"),("previous","Precedente"),("refresh_catalog","Aggiorna catalogo"),
("exclude","Escludi"),("exclude_right","Escludi destra"),("favorite_right","Preferita destra"),
("spotify_play_pause","Spotify play pause"),("spotify_next","Spotify successivo"),
("spotify_previous","Spotify precedente"),("spotify_verify","Spotify verifica")]

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameButton(hass.data[DOMAIN], *item) for item in ITEMS])

class FrameButton(FrameEntity, ButtonEntity):
    async def async_press(self):
        self.hub.send(self.key)

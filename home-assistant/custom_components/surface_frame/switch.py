from homeassistant.components.switch import SwitchEntity
from . import DOMAIN
from .entity import FrameEntity

ITEMS = [("paused","Pausa","pause"),("shuffle","Casuale","shuffle"),("smart_pairs","Collage","smart_pairs"),
("anniversary","Ricordi","anniversary"),("only_stars","Solo preferiti","only_stars"),("favorite","Preferita","favorite"),
("clock_visible","Orologio","clock_visible"),("weather_visible","Meteo","weather_visible"),
("show_place","Località","show_place"),("show_spotify_player","Lettore Spotify","show_spotify_player"),
("black_screen","Oscuramento","black_screen"),("display_off_enabled","Orario oscuramento","display_off_enabled"),
("spotify_shuffle","Spotify casuale","spotify_shuffle"),("spotify_repeat","Spotify ripeti","spotify_repeat")]

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameSwitch(hass.data[DOMAIN], *item) for item in ITEMS])

class FrameSwitch(FrameEntity, SwitchEntity):
    def __init__(self, hub, key, name, command):
        super().__init__(hub,key,name)
        self.command = command
    @property
    def is_on(self):
        return self.hub.state.get(self.key)
    async def async_turn_on(self, **kwargs):
        self.hub.send(self.command,True)
    async def async_turn_off(self, **kwargs):
        self.hub.send(self.command,False)

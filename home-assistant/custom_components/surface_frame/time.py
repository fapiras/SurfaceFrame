from datetime import time
from homeassistant.components.time import TimeEntity
from . import DOMAIN
from .entity import FrameEntity

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameTime(hass.data[DOMAIN],"display_off_time","Ora oscuramento"),
                        FrameTime(hass.data[DOMAIN],"display_on_time","Ora risveglio")])

class FrameTime(FrameEntity, TimeEntity):
    @property
    def native_value(self):
        try:
            return time.fromisoformat(self.hub.state.get(self.key, ""))
        except (ValueError,TypeError):
            return None
    async def async_set_value(self,value):
        self.hub.send(self.key,value.strftime("%H:%M"))

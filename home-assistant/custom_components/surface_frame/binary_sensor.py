from homeassistant.components.binary_sensor import BinarySensorEntity, BinarySensorDeviceClass
from . import DOMAIN
from .entity import FrameEntity

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameBinary(hass.data[DOMAIN], "online", "Online"),FrameBinary(hass.data[DOMAIN],"ac_power","Alimentazione"),FrameBinary(hass.data[DOMAIN],"has_partner","Collage attivo")])

class FrameBinary(FrameEntity, BinarySensorEntity):
    _attr_available = True
    @property
    def available(self):
        return True if self.key == "online" else self.hub.online
    @property
    def is_on(self):
        return self.hub.online if self.key == "online" else self.hub.state.get(self.key)

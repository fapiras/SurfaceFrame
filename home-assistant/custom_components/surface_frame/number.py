from homeassistant.components.number import NumberEntity, NumberMode
from . import DOMAIN
from .entity import FrameEntity

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameNumber(hass.data[DOMAIN],"brightness","Luminosità",5,100,"%"),
                        FrameNumber(hass.data[DOMAIN],"slide_seconds","Intervallo",3,3600,"s")])

class FrameNumber(FrameEntity, NumberEntity):
    _attr_mode = NumberMode.BOX
    _attr_native_step = 1
    def __init__(self,hub,key,name,minimum,maximum,unit):
        super().__init__(hub,key,name)
        self._attr_native_min_value = minimum
        self._attr_native_max_value = maximum
        self._attr_native_unit_of_measurement = unit
    @property
    def native_value(self):
        return self.hub.state.get(self.key)
    async def async_set_native_value(self,value):
        self.hub.send(self.key,int(value))

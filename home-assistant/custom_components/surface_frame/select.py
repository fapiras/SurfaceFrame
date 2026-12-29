from homeassistant.components.select import SelectEntity
from . import DOMAIN
from .entity import FrameEntity

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameSelect(hass.data[DOMAIN],"mode","Modalità",["frame","home","desktop"]),
                        FrameSelect(hass.data[DOMAIN],"brightness_mode","Modalità luminosità",["windows","manual","adaptive"])])

class FrameSelect(FrameEntity, SelectEntity):
    def __init__(self,hub,key,name,options):
        super().__init__(hub,key,name)
        self._attr_options = options
    @property
    def current_option(self):
        value = self.hub.state.get(self.key)
        return value if value in self.options else None
    async def async_select_option(self,option):
        if self.key == "mode" and option == "desktop":
            from homeassistant.exceptions import HomeAssistantError
            raise HomeAssistantError("La modalità desktop è di sola lettura.")
        self.hub.send(self.key,option)

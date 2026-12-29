from homeassistant.helpers.entity import DeviceInfo
from homeassistant.helpers.dispatcher import async_dispatcher_connect
from . import DOMAIN, SIGNAL

class FrameEntity:
    _attr_has_entity_name = True
    _attr_should_poll = False

    def __init__(self, hub, key, name):
        self.hub = hub
        self.key = key
        self._attr_name = name
        self._attr_suggested_object_id = "surface_frame_" + name.lower().replace(" ", "_").replace("à", "a").replace("è", "e").replace("ì", "i").replace("ò", "o").replace("ù", "u")
        self._attr_unique_id = f"surface_frame_{key}"
        self._attr_device_info = DeviceInfo(identifiers={(DOMAIN,"surface_frame")}, name="Surface Frame", manufacturer="Surface Frame")

    @property
    def available(self):
        return self.hub.online

    async def async_added_to_hass(self):
        await super().async_added_to_hass()
        self.async_on_remove(async_dispatcher_connect(self.hass, SIGNAL, self.async_write_ha_state))

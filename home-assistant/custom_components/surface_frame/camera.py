from homeassistant.components.camera import Camera
from . import DOMAIN, SIGNAL
from .entity import FrameEntity

async def async_setup_entry(hass, entry, async_add_entities):
    async_add_entities([FrameCamera(hass.data[DOMAIN],"photo","Foto"),FrameCamera(hass.data[DOMAIN],"cover","Copertina")])

class FrameCamera(FrameEntity, Camera):
    def __init__(self,hub,key,name):
        Camera.__init__(self)
        FrameEntity.__init__(self,hub,key,name)
    async def async_camera_image(self, width=None, height=None):
        return self.hub.images.get(self.key) or None

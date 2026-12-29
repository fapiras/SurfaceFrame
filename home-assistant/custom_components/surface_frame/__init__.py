import asyncio
import base64
import logging
import voluptuous as vol
from homeassistant.components import websocket_api
from homeassistant.config_entries import ConfigEntry
from homeassistant.core import HomeAssistant, callback
from homeassistant.helpers.dispatcher import async_dispatcher_send

DOMAIN = "surface_frame"
SIGNAL = "surface_frame_update"
PLATFORMS = ["sensor", "binary_sensor", "button", "switch", "number", "select", "camera", "time"]
_LOGGER = logging.getLogger(__name__)

class Hub:
    def __init__(self, hass):
        self.hass = hass
        self.connection = None
        self.subscription = None
        self.state = {}
        self.images = {}
        self.sequence = 0
        self.timeout = None

    @callback
    def arm_timeout(self):
        if self.timeout:
            self.timeout.cancel()
        self.timeout = self.hass.loop.call_later(55, self.disconnect)

    @callback
    def disconnect(self):
        if self.timeout:
            self.timeout.cancel()
            self.timeout = None
        self.connection = None
        self.subscription = None
        self.state = {}
        self.images = {}
        self.changed()

    @property
    def online(self):
        return self.connection is not None

    def send(self, command, value=None):
        if not self.online:
            from homeassistant.exceptions import HomeAssistantError
            raise HomeAssistantError("Surface Frame non connesso")
        self.sequence += 1
        self.connection.send_message(websocket_api.event_message(self.subscription, {
            "command": command, "value": value, "request_id": self.sequence
        }))

    @callback
    def changed(self):
        async_dispatcher_send(self.hass, SIGNAL)

@websocket_api.websocket_command({vol.Required("type"): "surface_frame/subscribe"})
@websocket_api.require_admin
@websocket_api.async_response
async def subscribe(hass, connection, msg):
    hub = hass.data[DOMAIN]
    if hub.connection is not None:
        connection.send_error(msg["id"], "already_connected", "Surface Frame giÃ  connesso")
        return
    hub.connection = connection
    hub.subscription = msg["id"]
    def unsubscribe():
        if hub.connection is connection:
            hub.disconnect()
    hub.arm_timeout()
    connection.subscriptions[msg["id"]] = unsubscribe
    connection.send_result(msg["id"])
    hub.changed()

@websocket_api.websocket_command({vol.Required("type"): "surface_frame/state", vol.Required("data"): dict})
@websocket_api.require_admin
@websocket_api.async_response
async def state(hass, connection, msg):
    hub = hass.data[DOMAIN]
    if hub.connection is not connection:
        connection.send_error(msg["id"], "not_registered", "Connessione non registrata")
        return
    hub.arm_timeout()
    hub.state = msg["data"]
    hub.changed()
    connection.send_result(msg["id"])

@websocket_api.websocket_command({vol.Required("type"): "surface_frame/image",
                                  vol.Required("kind"): vol.In(["photo", "cover"]),
                                  vol.Required("jpeg"): str})
@websocket_api.require_admin
@websocket_api.async_response
async def image(hass, connection, msg):
    hub = hass.data[DOMAIN]
    if hub.connection is not connection:
        connection.send_error(msg["id"], "not_registered", "Connessione non registrata")
        return
    try:
        if len(msg["jpeg"]) > 700000:
            raise ValueError()
        data = base64.b64decode(msg["jpeg"], validate=True)
        if data and (not data.startswith(b"\xff\xd8") or not data.endswith(b"\xff\xd9")):
            raise ValueError()
    except ValueError:
        connection.send_error(msg["id"], "invalid_image", "JPEG non valido")
        return
    hub.images[msg["kind"]] = data
    hub.changed()
    connection.send_result(msg["id"])

async def async_setup(hass: HomeAssistant, config: dict):
    return True

async def async_setup_entry(hass: HomeAssistant, entry: ConfigEntry):
    hub = Hub(hass)
    hass.data[DOMAIN] = hub
    if not hass.data.get(DOMAIN + "_registered"):
        for handler in (subscribe, state, image):
            websocket_api.async_register_command(hass, handler)
        hass.data[DOMAIN + "_registered"] = True
    await hass.config_entries.async_forward_entry_setups(entry, PLATFORMS)
    return True

async def async_unload_entry(hass, entry):
    unloaded = await hass.config_entries.async_unload_platforms(entry, PLATFORMS)
    if unloaded:
        hub = hass.data[DOMAIN]
        if hub.connection:
            hub.disconnect()
    return unloaded

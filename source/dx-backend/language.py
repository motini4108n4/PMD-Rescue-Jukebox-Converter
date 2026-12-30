import ctypes, locale, os, json
from ctypes import wintypes

def settings_path():
    """Per-user writable settings location for installed and source builds."""
    base = os.environ.get("RTDX_SETTINGS_DIR") or os.environ.get("APPDATA") or os.path.join(
        os.path.expanduser("~"), "AppData", "Roaming")
    return os.path.join(base, "Rescue Team DX OST Tool", "settings.json")

def load_user_settings():
    """Read user preferences; corrupt or legacy JSON safely falls back."""
    try:
        with open(settings_path(), encoding="utf-8") as stream:
            value = json.load(stream)
        return value if isinstance(value, dict) else {}
    except (OSError, ValueError, TypeError):
        return {}

def windows_preferred_language():
    """Return a supported language code using Windows' preferred UI list."""
    tags = []
    if os.name == "nt":
        try:
            kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
            get_languages = kernel32.GetUserPreferredUILanguages
            get_languages.argtypes = [wintypes.DWORD, ctypes.POINTER(wintypes.ULONG),
                                      wintypes.LPWSTR, ctypes.POINTER(wintypes.ULONG)]
            get_languages.restype = wintypes.BOOL
            count = wintypes.ULONG()
            size = wintypes.ULONG()
            flags = 0x8  # MUI_LANGUAGE_NAME: BCP 47 names such as ja-JP.
            if get_languages(flags, ctypes.byref(count), None, ctypes.byref(size)):
                buffer = ctypes.create_unicode_buffer(size.value)
                if get_languages(flags, ctypes.byref(count), buffer,
                                 ctypes.byref(size)):
                    tags = [tag for tag in buffer[:].split("\0") if tag]
        except (AttributeError, OSError, TypeError, ValueError):
            tags = []
    if not tags:
        if os.name == "nt":
            return "ja"
        try:
            fallback = locale.getlocale()[0] or os.environ.get("LANG", "")
        except (TypeError, ValueError):
            fallback = ""
        tags = [fallback.replace("_", "-")]
    return language_code_from_tags(tags)

def language_code_from_tags(tags):
    """Normalize preferred BCP 47 tags, including script-based Chinese."""
    for tag in tags:
        norm = str(tag).replace("_", "-").lower()
        parts = norm.split("-")
        if parts[0] == "ja":
            return "ja"
        if parts[0] == "en":
            return "en"
        if parts[0] == "ko":
            return "ko"
        if parts[0] == "zh":
            if any(p in ("hant", "tw", "hk", "mo") for p in parts[1:]):
                return "zh-TW"
            if any(p in ("hans", "cn", "sg") for p in parts[1:]):
                return "zh-CN"
    return "ja"

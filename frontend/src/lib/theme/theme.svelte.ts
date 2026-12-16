import { setTheme } from "mode-watcher";
import { untrack } from "svelte";
import { MediaQuery } from "svelte/reactivity";

/** Stored as a profile's theme to follow the device's light or dark setting. */
export const SYSTEM_THEME = "system";
export const DEFAULT_THEME = "winter";
// Daisy UI's winter and night share a palette, so switching with the device doesn't feel like a new app
const DARK_THEME = "night";

const prefersDark = new MediaQuery("prefers-color-scheme: dark");

/** Applies a stored theme; call it from an effect so "system" follows the device as it changes. */
export function applyTheme(theme: string | null | undefined) {
  if (!theme) return;
  const resolved =
    theme === SYSTEM_THEME
      ? prefersDark.current
        ? DARK_THEME
        : DEFAULT_THEME
      : theme;
  // setTheme reads mode-watcher's own state, which would make the calling effect loop
  untrack(() => setTheme(resolved));
}

<script lang="ts">
  import "./layout.css";

  import { ModeWatcher } from "mode-watcher";
  import Toasts from "#lib/components/UtilityComponents/Toasts.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { applyTheme, DEFAULT_THEME } from "#lib/theme/theme.svelte.js";
  let { children } = $props();

  $effect(() => applyTheme($currentUserInformation.defaultTheme));
</script>

<svelte:head>
  <link rel="icon" href="/favicon.ico" sizes="48x48" />
  <link rel="icon" type="image/png" href="/favicon-96x96.png" sizes="96x96" />
  <link rel="apple-touch-icon" href="/apple-touch-icon.png" />
  <link rel="manifest" href="/site.webmanifest" />
  <meta name="apple-mobile-web-app-title" content="Mods Together" />
  <meta
    name="description"
    content="Plan your NUS timetable with friends, live. Import from NUSMods and see everyone's lessons side by side."
  />
</svelte:head>
<ModeWatcher defaultTheme={DEFAULT_THEME}></ModeWatcher>
{@render children()}
<Toasts />

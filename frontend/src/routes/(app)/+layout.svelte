<script lang="ts">
  import RequireSession from "#lib/components/UtilityComponents/RequireSession.svelte";
  import type { LayoutProps } from "./$types";
  import NavigationBar from "./NavigationBar.svelte";

  let { children }: LayoutProps = $props();
</script>

<RequireSession>
  <NavigationBar {children}></NavigationBar>
</RequireSession>

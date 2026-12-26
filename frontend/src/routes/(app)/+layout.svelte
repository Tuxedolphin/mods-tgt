<script lang="ts">
  import RequireSession from "#lib/components/UtilityComponents/RequireSession.svelte";
  import type { LayoutProps } from "./$types";
  import NavigationBar from "./NavigationBar.svelte";

  let { children }: LayoutProps = $props();
</script>

<!-- The header stays put while the session is checked, so only the page under it has to load -->
<NavigationBar>
  <RequireSession {children} />
</NavigationBar>

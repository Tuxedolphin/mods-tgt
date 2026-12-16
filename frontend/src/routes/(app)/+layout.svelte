<script lang="ts">
  import RequireSession from "$lib/components/UtilityComponents/RequireSession.svelte";
  import type { LayoutProps } from "./$types";
  import NavigationBar from "./NavigationBar.svelte";

  let { data, children, params }: LayoutProps = $props();
</script>

<RequireSession>
  <NavigationBar {children} {data} {params}></NavigationBar>
</RequireSession>

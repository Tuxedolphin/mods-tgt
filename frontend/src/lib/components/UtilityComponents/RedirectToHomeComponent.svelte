<script lang="ts">
  import { onMount } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { restoreSession } from "#lib/auth/session.js";

  // Sends people who are still signed in straight to their timetables
  onMount(async () => {
    try {
      if (await restoreSession()) {
        await goto(resolve("/(app)/home"));
      }
    } catch {
      // Offline: stay on the landing page
    }
  });
</script>

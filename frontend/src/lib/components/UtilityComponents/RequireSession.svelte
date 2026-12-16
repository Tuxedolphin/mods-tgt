<script lang="ts">
  import { onMount, type Snippet } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { restoreSession, session } from "$lib/auth/session";
  import { clearUserData } from "$lib/shared/shared.svelte";

  let { children }: { children: Snippet } = $props();
  let unreachable = $state(false);

  async function check() {
    unreachable = false;
    try {
      if ($session === "signed-in" || (await restoreSession())) return;
      clearUserData();
      await goto(
        `${resolve("/login")}#error_description=${encodeURIComponent("Please log in to continue.")}`,
      );
    } catch {
      unreachable = true;
    }
  }

  onMount(check);
</script>

{#if $session === "signed-in"}
  {@render children()}
{:else if unreachable}
  <div role="alert" class="alert alert-warning m-4">
    <span>Can't reach the server. Check your connection.</span>
    <button class="btn btn-sm" onclick={check}>Try again</button>
  </div>
{:else}
  <div class="flex justify-center p-8">
    <span class="loading loading-spinner loading-lg" aria-label="Loading"></span>
  </div>
{/if}

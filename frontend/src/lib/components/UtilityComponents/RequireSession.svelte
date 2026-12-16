<script lang="ts">
  import { onMount, type Snippet } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { restoreSession, session } from "$lib/auth/session";
  import { clearUserData } from "$lib/shared/shared.svelte";
  import { get_user_info } from "$lib/utils/db_operations";

  let { children }: { children: Snippet } = $props();
  let unreachable = $state(false);
  let profileLoaded = false;

  async function check() {
    unreachable = false;
    try {
      if ($session === "signed-in" || (await restoreSession())) {
        // The stored profile may be from another device's edits; refresh it once per visit
        if (!profileLoaded) {
          profileLoaded = true;
          void get_user_info();
        }
        return;
      }
      clearUserData();
      await goto(
        `${resolve("/login")}#info_message=${encodeURIComponent("Please log in to continue.")}`,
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
  <div role="alert" class="m-4 alert alert-warning">
    <span>Can't reach the server. Check your connection.</span>
    <button class="btn btn-sm" onclick={check}>Try again</button>
  </div>
{:else}
  <div class="flex justify-center p-8">
    <span class="loading loading-lg loading-spinner" aria-label="Loading"
    ></span>
  </div>
{/if}

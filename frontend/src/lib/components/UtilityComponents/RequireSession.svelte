<script lang="ts">
  import { isHTTPError } from "ky";
  import { onMount, type Snippet } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { restoreSession, session } from "$lib/auth/session";
  import { clearUserData } from "$lib/shared/shared.svelte";
  import { get_user_info } from "$lib/utils/db_operations";

  let { children }: { children: Snippet } = $props();
  let problem = $state("");
  let profileLoaded = false;

  async function check() {
    problem = "";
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
    } catch (error) {
      problem =
        isHTTPError(error) && error.response.status === 429
          ? "The server is busy right now. Please try again in a minute."
          : "Can't reach the server. Check your connection.";
    }
  }

  onMount(check);
</script>

{#if $session === "signed-in"}
  {@render children()}
{:else if problem}
  <div role="alert" class="m-4 alert alert-warning">
    <span>{problem}</span>
    <button class="btn btn-sm" onclick={check}>Try again</button>
  </div>
{:else}
  <div class="flex justify-center p-8">
    <span class="loading loading-lg loading-spinner" aria-label="Loading"
    ></span>
  </div>
{/if}

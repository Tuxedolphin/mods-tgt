<script lang="ts">
  import { notify } from "$lib/stores/toasts";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";
  import type { Profile } from "$lib/types/db_raw_types";
  import {
    get_user_info,
    update_user_preferences,
    update_user_profile,
  } from "$lib/utils/db_operations";
  import {
    colours,
    default_colour_fallback,
  } from "$lib/utils/formatting_utils";
  import HandleField from "$lib/components/Profile/HandleField.svelte";
  import { daisy_ui_themes } from "$lib/utils/frontend_utils";
  import { Check } from "@lucide/svelte";
  import { onMount } from "svelte";
  let welcome_back = $state(false);
  let loading = $state(false);

  let current_user_info = $state({} as Profile);

  onMount(async () => {
    const urlParams = new URLSearchParams(window.location.search);

    if (urlParams.get("action") === "back") {
      welcome_back = true;
    }

    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;

      if (!current_user_info.colour) {
        current_user_info.colour = default_colour_fallback;
      }

      if (!current_user_info.defaultTheme) {
        current_user_info.defaultTheme = "winter";
      } else {
        if (!daisy_ui_themes.includes(current_user_info.defaultTheme)) {
          current_user_info.defaultTheme = "winter";
        }
      }
    } else {
      notify.error(user_info.error);
    }
  });

  async function update_account() {
    change_error = "";
    loading = true;
    const change = await update_user_profile(current_user_info);
    if (change.isErr()) {
      change_error = change.error;
      loading = false;
      return;
    }

    // The profile is what the app needs, so a failed colour or theme shouldn't block it
    const change_preferences = await update_user_preferences(current_user_info);
    await get_user_info();
    loading = false;
    if (change_preferences.isErr()) {
      notify.error(
        `Your profile was saved, but your colour and theme weren't. You can set them in Settings.`,
      );
    }

    goto(resolve("/(app)/home"));
  }

  let handle_invalid = $state(false);
  let change_error = $state("");
</script>

<svelte:head><title>Welcome · Mods Together</title></svelte:head>

<ModTogetherHero attempt_redirect={false}>
  {#if welcome_back}
    <h1 class="font-semibold">
      Mods Together was updated recently, we will need some new information from
      you!
    </h1>
  {:else}
    <h1 class="font-semibold">
      Welcome to Mods Together, tell us more about you!
    </h1>
  {/if}

  <fieldset class="fieldset">
    <legend class="fieldset-legend">Your name:</legend>
    <input type="text" class="input" bind:value={current_user_info.username} />
    {#if change_error}
      <p class="text-error">{change_error}</p>
    {/if}
  </fieldset>

  <HandleField
    bind:value={current_user_info.handle!}
    bind:invalid={handle_invalid}
  />
  <fieldset class="fieldset">
    <legend class="fieldset-legend">What's your favorite colour?</legend>
    <div class="grid grid-cols-8 gap-1">
      {#each colours as colour (colour)}
                <button
          aria-label={colour.slice(3, colour.lastIndexOf("-"))}
          aria-pressed={current_user_info.colour === colour}
          onclick={() => {
            current_user_info.colour = colour;
          }}
          class="flex items-center justify-around {colour} w-8 h-8 rounded-4xl text-black"
        >
          {#if current_user_info.colour === colour}
            <Check></Check>
          {/if}
        </button>
      {/each}
    </div>
  </fieldset>

  <fieldset class="fieldset">
    <button
      onclick={async () => {
        await update_account();
      }}
      class="btn btn-primary max-w-xs"
      disabled={loading || handle_invalid}
      >Save Changes</button
    >
  </fieldset>
</ModTogetherHero>

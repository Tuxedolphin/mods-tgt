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
  import { SYSTEM_THEME } from "$lib/theme/theme.svelte";
  import RequireSession from "$lib/components/UtilityComponents/RequireSession.svelte";
  import { session } from "$lib/auth/session";
  import { Check } from "@lucide/svelte";
  import { onMount } from "svelte";
  let welcome_back = $state(false);
  let loading = $state(false);

  let current_user_info = $state({} as Profile);

  onMount(() => {
    welcome_back =
      new URLSearchParams(window.location.search).get("action") === "back";
  });

  // Someone signed out is sent to log in by RequireSession; load only once they're in
  let profileRequested = false;
  $effect(() => {
    if ($session !== "signed-in" || profileRequested) return;
    profileRequested = true;
    void loadProfile();
  });

  async function loadProfile() {
    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;

      if (!current_user_info.colour) {
        current_user_info.colour = default_colour_fallback;
      }

      const theme = current_user_info.defaultTheme;
      if (
        !theme ||
        !(theme === SYSTEM_THEME || daisy_ui_themes.includes(theme))
      ) {
        current_user_info.defaultTheme = SYSTEM_THEME;
      }
    } else {
      notify.error(user_info.error);
    }
  }

  async function update_account() {
    if (loading || handle_invalid) return;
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
  <RequireSession>
    {#if welcome_back}
      <h1 class="font-semibold">
        Mods Together has been updated, and we need a little more about you.
      </h1>
    {:else}
      <h1 class="font-semibold">
        Welcome to Mods Together! Tell us a little about you.
      </h1>
    {/if}

    <form
      class="flex flex-col"
      onsubmit={(e) => {
        e.preventDefault();
        void update_account();
      }}
    >
      <fieldset class="fieldset">
        <label class="fieldset-legend" for="welcome-name">Your name</label>
        <input
          id="welcome-name"
          type="text"
          class="input"
          autocomplete="name"
          required
          maxlength="50"
          bind:value={current_user_info.username}
        />
      </fieldset>

      <HandleField
        bind:value={current_user_info.handle!}
        bind:invalid={handle_invalid}
      />
      <fieldset class="fieldset">
        <legend class="fieldset-legend">Favourite colour</legend>
        <div class="grid grid-cols-8 gap-1">
          {#each colours as colour (colour)}
            <button
              type="button"
              aria-label={colour.slice(3, colour.lastIndexOf("-"))}
              aria-pressed={current_user_info.colour === colour}
              onclick={() => {
                current_user_info.colour = colour;
              }}
              class="flex items-center justify-around {colour} h-8 w-8 rounded-4xl text-black"
            >
              {#if current_user_info.colour === colour}
                <Check aria-hidden="true"></Check>
              {/if}
            </button>
          {/each}
        </div>
      </fieldset>

      <div role="alert">
        {#if change_error}
          <p class="text-sm text-error-text">{change_error}</p>
        {/if}
      </div>
      <button
        type="submit"
        class="btn mt-2 max-w-xs btn-primary"
        disabled={loading || handle_invalid}
      >
        {#if loading}<span class="loading loading-xs loading-spinner"
          ></span>{/if}
        Save and continue
      </button>
    </form>
  </RequireSession>
</ModTogetherHero>

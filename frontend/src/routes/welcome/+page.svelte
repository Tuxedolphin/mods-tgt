<script lang="ts">
  import { notify } from "#lib/stores/toasts.js";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import ModTogetherHero from "#lib/components/LoginPage/ModTogetherHero.svelte";
  import type { Profile } from "#lib/types/db_raw_types.js";
  import { get_user_info, save_profile } from "#lib/utils/db_operations.js";
  import { startingColour } from "#lib/utils/formatting_utils.js";
  import { takeReturnPath } from "#lib/utils/redirect.js";
  import LoadError from "#lib/components/UtilityComponents/LoadError.svelte";
  import PersonBlob from "#lib/components/Profile/PersonBlob.svelte";
  import HandleField from "#lib/components/Profile/HandleField.svelte";
  import ColourPicker from "#lib/components/Profile/ColourPicker.svelte";
  import { daisy_ui_themes } from "#lib/utils/frontend_utils.js";
  import { OWN_THEMES, SYSTEM_THEME } from "#lib/theme/theme.svelte.js";
  import RequireSession from "#lib/components/UtilityComponents/RequireSession.svelte";
  import { session } from "#lib/auth/session.js";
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

  let load_error = $state("");

  async function loadProfile() {
    load_error = "";
    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;

      if (!current_user_info.colour) {
        current_user_info.colour = startingColour(current_user_info.userId);
      }

      const theme = current_user_info.defaultTheme;
      if (
        !theme ||
        !(
          theme === SYSTEM_THEME ||
          OWN_THEMES.some((own) => own.value === theme) ||
          daisy_ui_themes.includes(theme)
        )
      ) {
        current_user_info.defaultTheme = SYSTEM_THEME;
      }
    } else {
      load_error = user_info.error;
    }
  }

  async function update_account() {
    if (loading || handle_invalid) return;
    change_error = "";
    loading = true;
    const saved = await save_profile(current_user_info);
    loading = false;
    if (saved.isErr()) {
      change_error = saved.error;
      return;
    }
    // The profile is what the app needs, so a failed colour or theme shouldn't block it
    if (saved.value.preferencesError) {
      notify.error(
        `Your profile was saved, but your colour and theme weren't. You can set them in Settings.`,
      );
    }

    goto(takeReturnPath() ?? resolve("/(app)/home"));
  }

  let handle_invalid = $state(false);
  let change_error = $state("");
</script>

<svelte:head><title>Welcome · Mods Together</title></svelte:head>

{#snippet you()}
  {#if current_user_info.userId}
    <PersonBlob profile={current_user_info} detailed class="size-36" />
  {/if}
{/snippet}

<ModTogetherHero attempt_redirect={false} art={you}>
  <RequireSession>
    {#if welcome_back}
      <h1 class="font-semibold text-balance">
        Mods Together has been updated, and we need a little more about you.
      </h1>
    {:else}
      <h1 class="font-semibold text-balance">
        Welcome to Mods Together! Tell us a little about you.
      </h1>
    {/if}

    <!-- Only once the profile is in, as it would replace anything typed before -->
    {#if current_user_info.userId}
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
        <ColourPicker bind:value={current_user_info.colour} />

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
    {:else if load_error}
      <LoadError message={load_error} onretry={loadProfile} />
    {:else}
      <div
        role="status"
        aria-label="Loading your profile"
        class="flex flex-col gap-3"
      >
        {#each { length: 3 }, i (i)}
          <div class="h-4 w-24 skeleton"></div>
          <div class="h-10 w-full skeleton"></div>
        {/each}
      </div>
    {/if}
  </RequireSession>
</ModTogetherHero>

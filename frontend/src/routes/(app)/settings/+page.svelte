<script lang="ts">
  import { onMount } from "svelte";
  import PageHeading from "#lib/components/PageHeading.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { notify } from "#lib/stores/toasts.js";
  import {
    DARK_THEME,
    DEFAULT_THEME,
    OWN_THEMES,
    SYSTEM_THEME,
  } from "#lib/theme/theme.svelte.js";
  import type { Profile } from "#lib/types/db_raw_types.js";
  import {
    get_user_info,
    update_user_preferences,
  } from "#lib/utils/db_operations.js";
  import { daisy_ui_themes } from "#lib/utils/frontend_utils.js";
  import ThemeSample from "./ThemeSample.svelte";

  let profile: Profile | undefined = $state();
  const CHOICES = [
    {
      value: SYSTEM_THEME,
      label: "Match my device",
      samples: [DEFAULT_THEME, DARK_THEME],
    },
    ...OWN_THEMES.map((own) => ({ ...own, samples: [own.value] })),
  ];
  const others = daisy_ui_themes.toSorted();

  onMount(async () => {
    const loaded = await get_user_info();
    if (loaded.isOk()) profile = loaded.value;
    else notify.error(loaded.error);
  });

  let latest = 0;
  /** Changes at once and saves behind it; the root layout applies whatever theme the profile holds. */
  async function choose(theme: string) {
    if (!profile || !theme || theme === profile.defaultTheme) return;
    const before = profile.defaultTheme;
    const request = ++latest;
    profile.defaultTheme = theme;
    $currentUserInformation.defaultTheme = theme;
    const saved = await update_user_preferences($state.snapshot(profile));
    if (request !== latest) return;
    if (saved.isErr()) {
      profile.defaultTheme = before;
      $currentUserInformation.defaultTheme = before;
      notify.error(`Your theme wasn't saved: ${saved.error}`);
    } else {
      notify.success("Theme saved.");
    }
  }
</script>

<PageHeading title="Settings" />
<hr class="my-2 border-base-300" />

{#if profile}
  <fieldset class="mt-4 max-w-2xl">
    <legend class="mb-2 font-display font-medium">Theme</legend>
    <div class="grid gap-3 sm:grid-cols-3">
      {#each CHOICES as { value, label, samples } (value)}
        <label
          class="cursor-pointer overflow-hidden rounded-box border-[1.5px] border-base-content/80 has-checked:outline-3 has-checked:outline-offset-2 has-checked:outline-primary has-focus-visible:ring-2 has-focus-visible:ring-base-content"
        >
          <span class="flex">
            {#each samples as theme (theme)}<ThemeSample {theme} />{/each}
          </span>
          <span
            class="flex items-center gap-2 border-t-[1.5px] border-base-content/80 p-2 text-sm"
          >
            <input
              type="radio"
              name="theme"
              class="radio radio-sm"
              {value}
              checked={profile.defaultTheme === value}
              onchange={() => choose(value)}
            />
            {label}
          </span>
        </label>
      {/each}
    </div>
  </fieldset>

  <label class="fieldset-legend mt-4" for="settings-theme">More themes</label>
  <select
    id="settings-theme"
    class="select"
    value={others.includes(profile.defaultTheme ?? "")
      ? profile.defaultTheme
      : ""}
    onchange={(e) => choose(e.currentTarget.value)}
  >
    <option value="" disabled>Pick another</option>
    {#each others as theme (theme)}
      <option value={theme} class="capitalize">{theme}</option>
    {/each}
  </select>
{:else}
  <div role="status" aria-label="Loading settings" class="flex flex-col gap-2">
    <div class="h-4 w-16 skeleton"></div>
    <div class="h-28 max-w-2xl skeleton"></div>
  </div>
{/if}

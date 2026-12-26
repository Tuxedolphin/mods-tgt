<script lang="ts">
  import { onMount } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import ModTogetherHero from "#lib/components/LoginPage/ModTogetherHero.svelte";
  import { reset_password } from "#lib/utils/db_operations.js";
  import { sleep } from "#lib/utils/frontend_utils.js";

  let token_hash = $state("");
  let type = $state("");
  let passwordInput = $state("");
  let confirmPasswordInput = $state("");
  let loading = $state(false);
  let error = $state("");
  let success = $state("");
  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = success = "";
    if (passwordInput.length < 6) {
      error = "Passwords should be 6 characters or longer.";
      return;
    }
    if (passwordInput !== confirmPasswordInput) {
      error = "The passwords don't match.";
      return;
    }

    loading = true;
    const result = await reset_password(token_hash, passwordInput);
    if (result.isErr()) {
      error = result.error;
      loading = false;
      return;
    }
    success = "Your password has been changed. Taking you to login…";
    await sleep(3000);
    goto(resolve("/login"));
  }

  onMount(() => {
    const search_params = new URLSearchParams(window.location.search);

    for (const [key, value] of search_params) {
      if (key === "token_hash") {
        token_hash = value;
      }

      if (key === "type") {
        type = value;
      }
    }

    if (token_hash === "" || type === "") {
      goto(resolve("/"));
    }
  });
</script>

<svelte:head><title>Choose a new password · Mods Together</title></svelte:head>

<!-- Someone resetting a password may still be signed in here; staying put lets them finish -->
<ModTogetherHero attempt_redirect={false}>
  <form onsubmit={submit}>
    <fieldset
      class="fieldset w-xs rounded-box border border-base-300 bg-base-200 p-4"
    >
      <legend class="font-display text-lg font-semibold"
        >Choose a new password</legend
      >
      <p class="text-wrap text-error-text" role="alert">{error}</p>
      <p class="text-wrap text-success-text" role="status">{success}</p>

      <label class="label" for="reset-password">New password</label>
      <input
        id="reset-password"
        type="password"
        autocomplete="new-password"
        minlength="6"
        required
        bind:value={passwordInput}
        class="input"
        placeholder="At least 6 characters"
      />

      <label class="label" for="reset-confirm">Confirm password</label>
      <input
        id="reset-confirm"
        type="password"
        autocomplete="new-password"
        required
        bind:value={confirmPasswordInput}
        class="input"
        placeholder="Confirm password"
      />

      <button class="btn mt-4 btn-primary" disabled={loading}>
        {loading ? "Saving…" : "Change password"}
      </button>
      <a class="btn" href={resolve("/login")}>Back to login</a>
    </fieldset>
  </form>
</ModTogetherHero>

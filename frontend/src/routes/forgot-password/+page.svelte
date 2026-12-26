<script lang="ts">
  import { resolve } from "$app/paths";
  import ModTogetherHero from "#lib/components/LoginPage/ModTogetherHero.svelte";
  import { forgot_password } from "#lib/utils/db_operations.js";

  let emailInput = $state("");
  let loading = $state(false);
  let error = $state("");
  let success = $state("");

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = success = "";
    loading = true;
    const result = await forgot_password(emailInput);
    loading = false;
    if (result.isOk()) {
      success =
        "If you have an account with us, a reset email will arrive within 5 minutes. Please check your spam folder too.";
    } else {
      error = result.error;
    }
  }
</script>

<svelte:head><title>Reset your password · Mods Together</title></svelte:head>

<!-- Someone resetting a password may still be signed in here; staying put lets them finish -->
<ModTogetherHero attempt_redirect={false}>
  <form onsubmit={submit}>
    <fieldset
      class="fieldset w-xs rounded-box border border-base-300 bg-base-200 p-4"
    >
      <legend class="font-display text-lg font-semibold">Reset password</legend>
      <p class="text-wrap text-error-text" role="alert">{error}</p>
      <p class="text-wrap text-success-text" role="status">{success}</p>

      <label class="label" for="forgot-email">Email</label>
      <input
        id="forgot-email"
        type="email"
        autocomplete="email"
        required
        bind:value={emailInput}
        class="input"
        placeholder="Email"
      />

      <button class="btn mt-4 btn-primary" disabled={loading}>
        {loading ? "Sending…" : "Send reset email"}
      </button>
      <a class="btn" href={resolve("/login")}>Back to login</a>
    </fieldset>
  </form>
</ModTogetherHero>

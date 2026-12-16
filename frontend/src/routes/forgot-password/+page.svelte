<script lang="ts">
  import { resolve } from "$app/paths";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";
  import { forgot_password } from "$lib/utils/db_operations";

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

<ModTogetherHero>
  <form onsubmit={submit}>
    <fieldset
      class="fieldset bg-base-200 border-base-300 rounded-box w-xs border p-4"
    >
      <legend class="fieldset-legend">Reset password</legend>
      <p class="text-error text-wrap" role="alert">{error}</p>
      <p class="text-success text-wrap" role="status">{success}</p>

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

      <button class="btn btn-primary mt-4" disabled={loading}>
        {loading ? "Sending…" : "Send reset email"}
      </button>
      <a class="btn btn-ghost" href={resolve("/login")}>Back to login</a>
    </fieldset>
  </form>
</ModTogetherHero>

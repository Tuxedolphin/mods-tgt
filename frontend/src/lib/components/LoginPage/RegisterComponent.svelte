<script lang="ts">
  import { resolve } from "$app/paths";
  import { register_db } from "#lib/utils/db_operations.js";

  let emailInput = $state("");
  let passwordInput = $state("");
  let confirmPasswordInput = $state("");
  let loading = $state(false);
  let error = $state("");
  let success = $state("");

  async function register(e: SubmitEvent) {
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
    const result = await register_db(emailInput, passwordInput);
    loading = false;
    if (result.isErr()) {
      error = result.error;
    } else {
      success =
        "Thanks for registering! If this email hasn't been used before, a confirmation link is on its way. Check your spam folder too. School and company email servers sometimes block our emails, so a personal address works best.";
    }
  }
</script>

{#if success}
  <p class="text-wrap text-success-text" role="status">{success}</p>
{:else}
  <form onsubmit={register}>
    <fieldset
      class="fieldset w-xs rounded-box border border-base-300 bg-base-200 p-4"
    >
      <legend class="font-display text-lg font-semibold">Register</legend>
      <p class="text-wrap text-error-text" role="alert">{error}</p>

      <label class="label" for="register-email">Email</label>
      <input
        id="register-email"
        type="email"
        autocomplete="email"
        required
        bind:value={emailInput}
        class="validator input"
        placeholder="Email"
        aria-describedby="register-email-help"
      />
      <p
        id="register-email-help"
        class="text-left text-xs text-base-content/80"
      >
        Use a personal address. School and company ones often block our
        confirmation email.
      </p>

      <label class="label" for="register-password">Password</label>
      <input
        id="register-password"
        type="password"
        autocomplete="new-password"
        minlength="6"
        required
        bind:value={passwordInput}
        class="input"
        placeholder="At least 6 characters"
      />

      <label class="label" for="register-confirm">Confirm password</label>
      <input
        id="register-confirm"
        type="password"
        autocomplete="new-password"
        required
        bind:value={confirmPasswordInput}
        class="input"
        placeholder="Confirm password"
      />

      <button class="btn mt-4 btn-primary" disabled={loading}>
        {loading ? "Registering…" : "Register"}
      </button>
    </fieldset>
  </form>
  <a class="btn mt-3 w-full" href={resolve("/login")}>Back to login</a>
{/if}

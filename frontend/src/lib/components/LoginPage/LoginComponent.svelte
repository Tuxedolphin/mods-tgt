<script lang="ts">
  import { onMount } from "svelte";

  import { replaceState } from "$app/navigation";
  import { resolve } from "$app/paths";
  import LoginButton from "./LoginButton.svelte";

  let emailInput = $state("");
  let passwordInput = $state("");
  let errorMessage = $state("");
  let successMessage = $state("");
  let infoMessage = $state("");
  let loginButton: LoginButton | undefined = $state();
  onMount(() => {
    const hash = new URLSearchParams(window.location.hash.slice(1));
    errorMessage = hash.get("error_description") ?? "";
    successMessage = hash.get("success_message") ?? "";
    infoMessage = hash.get("info_message") ?? "";
    // Drop the message from the address bar so a reload doesn't show it again
    if (window.location.hash) {
      replaceState(window.location.pathname + window.location.search, {});
    }
  });
</script>

<div role="status">
  {#if successMessage}<p class="text-success-text">{successMessage}</p>{/if}
  {#if infoMessage}<p class="text-info-text">{infoMessage}</p>{/if}
</div>
<div role="alert">
  {#if errorMessage}<p class="text-error-text">{errorMessage}</p>{/if}
</div>
<form
  onsubmit={(e) => {
    e.preventDefault();
    loginButton?.login();
  }}
>
  <fieldset
    class="fieldset w-xs rounded-box border border-base-300 bg-base-200 p-4"
  >
    <legend class="fieldset-legend">Login</legend>

    <label class="label" for="login-email">Email</label>
    <input
      id="login-email"
      type="email"
      autocomplete="email"
      required
      bind:value={emailInput}
      class="validator input"
      placeholder="Email"
    />

    <label class="label" for="login-password">Password</label>
    <input
      id="login-password"
      type="password"
      autocomplete="current-password"
      required
      bind:value={passwordInput}
      class="input"
      placeholder="Password"
    />
    <LoginButton
      bind:this={loginButton}
      email={emailInput}
      password={passwordInput}
      bind:errorMessage
    ></LoginButton>
  </fieldset>
</form>
<div>
  <a class="underline" href={resolve("/forgot-password")}>Forgot password?</a>
</div>

<div>
  Don't have an account yet? <a class="underline" href={resolve("/register")}
    >Register here</a
  >
</div>

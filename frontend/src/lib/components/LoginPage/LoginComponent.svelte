<script lang="ts">
  import { onMount } from "svelte";

  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { rememberReturnPath, safeReturnPath } from "#lib/utils/redirect.js";
  import LoginButton from "./LoginButton.svelte";

  let emailInput = $state("");
  let passwordInput = $state("");
  let errorMessage = $state("");
  let successMessage = $state("");
  let infoMessage = $state("");
  let loginButton: LoginButton | undefined = $state();

  // Anyone can craft a link to this page, so only show the messages the app itself sends
  const KNOWN_MESSAGES = new Set([
    "Email confirmed! You can now log in.",
    "This confirmation link is invalid or has expired. Register again to get a new one.",
    "Please log in to continue.",
    "Your session has expired. Please log in again.",
    "You have been logged out.",
  ]);
  const known = (message: string | null) =>
    message && KNOWN_MESSAGES.has(message) ? message : "";

  onMount(() => {
    const next = new URLSearchParams(window.location.search).get("next");
    rememberReturnPath(next);
    const hash = new URLSearchParams(window.location.hash.slice(1));
    errorMessage = known(hash.get("error_description"));
    successMessage = known(hash.get("success_message"));
    infoMessage = known(hash.get("info_message"));
    // Often a friend's link, opened by someone who has no account yet
    if (
      infoMessage === "Please log in to continue." &&
      safeReturnPath(next)?.startsWith("/planner/")
    ) {
      infoMessage = "Log in or create an account to open that timetable.";
    }
    // Drop the message from the address bar so a reload doesn't show it again
    if (window.location.hash) {
      void goto(window.location.pathname + window.location.search, {
        shallow: true,
        replace: true,
      });
    }
  });
</script>

<div role="status">
  {#if successMessage}<p class="text-success-text">{successMessage}</p>{/if}
  {#if infoMessage}<p class="text-info-text">{infoMessage}</p>{/if}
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
    <legend class="font-display text-lg font-semibold">Log in</legend>

    <div role="alert">
      {#if errorMessage}
        <p class="alert alert-soft text-sm alert-error">
          {errorMessage}
        </p>
      {/if}
    </div>

    <label class="label" for="login-email">Email</label>
    <input
      id="login-email"
      type="email"
      autocomplete="email"
      required
      bind:value={emailInput}
      aria-invalid={errorMessage ? true : undefined}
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
      aria-invalid={errorMessage ? true : undefined}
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
<div class="mt-3 flex flex-col gap-2">
  <a class="btn" href={resolve("/register")}>Create an account</a>
  <a class="btn btn-ghost" href={resolve("/forgot-password")}
    >Forgot password?</a
  >
</div>

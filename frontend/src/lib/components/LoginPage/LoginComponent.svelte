<script lang="ts">
  import { onMount } from "svelte";

  import { goto, replaceState } from "$app/navigation";
  import { resolve } from "$app/paths";
  import LoginButton from "./LoginButton.svelte";

  let emailInput = $state("");
  let passwordInput = $state("");
  let errorMessage = $state("");
  let successMessage = $state("");
  let infoMessage = $state("");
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
  {#if successMessage}<p class="text-success">{successMessage}</p>{/if}
  {#if infoMessage}<p class="text-info">{infoMessage}</p>{/if}
</div>
<div role="alert">
  {#if errorMessage}<p class="text-error">{errorMessage}</p>{/if}
</div>
<fieldset
  class="fieldset bg-base-200 border-base-300 rounded-box w-xs border p-4"
>
  <legend class="fieldset-legend">Login</legend>

  <!-- svelte-ignore a11y_label_has_associated_control -->
  <label class="label">Email</label>
  <input
    type="email"
    bind:value={emailInput}
    class="input validator"
    placeholder="Email"
  />

  <!-- svelte-ignore a11y_label_has_associated_control -->
  <label class="label">Password</label>
  <input
    type="password"
    bind:value={passwordInput}
    class="input"
    placeholder="Password"
  />
  <LoginButton email={emailInput} password={passwordInput} bind:errorMessage
  ></LoginButton>
</fieldset>
<div>
  <button
    class="cursor-pointer underline"
    onclick={() => goto(resolve("/forgot-password"))}>Forgot Password?</button
  >
</div>

<div>
  Don't have an account yet? Register <button
    class="cursor-pointer underline"
    onclick={() => goto(resolve("/register"))}>here</button
  >
</div>

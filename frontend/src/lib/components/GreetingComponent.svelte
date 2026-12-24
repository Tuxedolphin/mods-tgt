<script lang="ts">
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
</script>

<h1 class="truncate text-2xl font-semibold max-sm:text-xl">
  {$currentUserInformation.username
    ? `Welcome, ${$currentUserInformation.username}`
    : "Welcome"}
</h1>

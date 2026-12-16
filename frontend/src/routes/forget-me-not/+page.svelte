<script lang="ts">
  import { onMount } from "svelte";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";

  let name = $state("");
  onMount(() => {
    const urlParams = new URLSearchParams(window.location.search);
    name = urlParams.get("user")!;
  });
</script>

<svelte:head><title>Goodbye · Mods Together</title></svelte:head>

<ModTogetherHero attempt_redirect={false}>
  <p>Your account has been successfully deleted.</p>

  <p class="pt-2 italic">It was great to mods-together with you,</p>
  <p class="p-2">{name} 💕</p>
  <p class="italic">
    We will always be here if you need to mods together again.
  </p>
</ModTogetherHero>

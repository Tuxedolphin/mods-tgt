<script lang="ts">
  import { page } from "$app/state";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";

  const name = $derived(page.state.farewellName ?? "");
</script>

<svelte:head><title>Goodbye · Mods Together</title></svelte:head>

<ModTogetherHero attempt_redirect={false}>
  <p>Your account has been successfully deleted.</p>

  <p class="pt-2 italic">It was great to mods-together with you,</p>
  {#if name}<p class="p-2">{name} 💕</p>{/if}
  <p class="italic">
    We will always be here if you need to mods together again.
  </p>
</ModTogetherHero>

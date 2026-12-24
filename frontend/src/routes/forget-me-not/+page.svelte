<script lang="ts">
  import { page } from "$app/state";
  import mods_tgt_byebye from "#lib/assets/mods_tgt_byebye.png?enhanced";
  import ModTogetherHero from "#lib/components/LoginPage/ModTogetherHero.svelte";

  const name = $derived(page.state.farewellName ?? "");
</script>

<svelte:head><title>Goodbye · Mods Together</title></svelte:head>

{#snippet tumbling()}
  <enhanced:img class="w-56" src={mods_tgt_byebye} alt="" />
{/snippet}

<ModTogetherHero attempt_redirect={false} art={tumbling}>
  <p>Your account has been successfully deleted.</p>

  <p class="pt-2 italic">It was great to mods-together with you,</p>
  {#if name}<p class="p-2">{name} 💕</p>{/if}
  <p class="italic">
    We will always be here if you need to mods together again.
  </p>
</ModTogetherHero>

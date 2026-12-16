<script lang="ts">
  import LoginComponent from "$lib/components/LoginPage/LoginComponent.svelte";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";
</script>

<svelte:head><title>Log in · Mods Together</title></svelte:head>

<ModTogetherHero>
  <div class="alert alert-soft text-sm alert-warning text-base-content">
    Mods Together is in beta, so keep your own copy of anything important, such
    as a NUSMods link.
  </div>

  <p class="py-2 text-sm">
    Found a problem? <a
      class="link"
      href="https://forms.gle/Aggf9kMYjaLchtrPA"
      target="_blank"
      rel="noopener">Tell us about it</a
    >.
  </p>
  <LoginComponent></LoginComponent>
</ModTogetherHero>

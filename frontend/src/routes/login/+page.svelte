<script lang="ts">
  import LoginComponent from "$lib/components/LoginPage/LoginComponent.svelte";
  import ModTogetherHero from "$lib/components/LoginPage/ModTogetherHero.svelte";
</script>

<svelte:head><title>Log in · Mods Together</title></svelte:head>

<ModTogetherHero>
  <div class="alert alert-soft text-center alert-error">
    <span>⚠️ </span>
    Mods Together is in Beta. Timetable information might be lost during certain version
    changes. Remember to always keep a safe copy with you. Happy Modding!
  </div>

  <div class="py-2">
    <div class="rounded-2xl bg-info p-2 text-info-content">
      You may report any issues <a
        class="underline"
        href="https://forms.gle/Aggf9kMYjaLchtrPA">here</a
      >
    </div>
  </div>
  <LoginComponent></LoginComponent>
</ModTogetherHero>

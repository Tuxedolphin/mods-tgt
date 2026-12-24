<script lang="ts">
  import { resolve } from "$app/paths";
  import ModTogetherHero from "#lib/components/LoginPage/ModTogetherHero.svelte";
  import SampleWeek from "#lib/components/LoginPage/SampleWeek.svelte";
</script>

<svelte:head
  ><title>Plan your timetable with friends · Mods Together</title></svelte:head
>

<ModTogetherHero>
  <SampleWeek />

  <p class="mt-5">
    It's a lot like NUSMods, but you plan with your friends, live. See which
    classes you share, and when everyone is free for lunch.
  </p>

  <div class="mt-5 flex flex-col gap-2">
    <a class="btn btn-primary" href={resolve("/register")}>Create an account</a>
    <a class="btn" href={resolve("/login")}>Log in</a>
  </div>
</ModTogetherHero>

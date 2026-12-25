<script lang="ts">
  import PageHeading from "#lib/components/PageHeading.svelte";
  import zhu_zhen from "#lib/assets/zhuzhen.jpg?enhanced";
  import xin_jie from "#lib/assets/xinjie.jpg?enhanced";
  import jordan from "#lib/assets/jordan.jpg?enhanced";
  import nus_mods_logo from "#lib/assets/nusmods_logo.png?enhanced";
  import { HandHeart } from "@lucide/svelte";
  import type { Snippet } from "svelte";

  type Picture = typeof zhu_zhen;
</script>

<PageHeading title="Credits" />

{#snippet credit(
  name: string,
  role: string,
  tagline: string,
  about: Snippet,
  photo?: Picture,
)}
  <div class="flex gap-4 py-4 sm:gap-6">
    {#if photo}
      <div>
        <enhanced:img
          class="w-16 max-w-none rounded-full sm:w-28"
          alt=""
          src={photo}
        />
      </div>
    {:else}
      <div
        class="flex size-16 shrink-0 items-center justify-center rounded-full bg-base-300 sm:size-28"
      >
        <HandHeart class="size-10 sm:size-20" />
      </div>
    {/if}
    <div class="flex min-w-0 flex-col gap-1">
      <h3 class="text-xl font-semibold">{name}</h3>
      <p class="text-sm text-base-content/80">{role}</p>
      <p class="italic">{tagline}</p>
      <div>{@render about()}</div>
    </div>
  </div>
{/snippet}

<div class="max-w-2xl wrap-break-word">
  <div class="flex flex-col gap-3">
    <p>
      Mods Together is a project created by Zhuzhen and Jordan, under the team
      name Zhun, for NUS Orbital 2026. It allows you to plan mods live with
      friends, and supports live syncing of timetable data across devices.
    </p>

    <p>
      This project was created to solve an issue that is often seen when
      planning mods, which is during the stressful time of course registration,
      everyone is sending copies of their timetables to different groups of
      friends, and it makes it a logistical nightmare for you, as well as a bad
      experience for your phone's storage too.
    </p>
  </div>

  <h2 class="mt-10 text-lg font-semibold">Core team</h2>
  {#snippet about_zhuzhen()}
    Hello there 🙂
  {/snippet}
  {@render credit(
    "Zhuzhen",
    "Backend & Database Development",
    "Responsible for the creation and storage of your Mods Together data, as well as the live communication features!",
    about_zhuzhen,
    zhu_zhen,
  )}

  {#snippet about_jordan()}
    I love to learn languages, both real ones and ones in the digital world. My
    hobbies include game development (both playing and making), reading and
    taking photos. I enjoy making products that can help people or make them
    happy, hope Mods Together has done that for you. 😊 You can find me on my <a
      href="https://jyodann.com/"
      class="link"
      target="_blank">website</a
    >
    or
    <a href="https://github.com/jyodann" class="link" target="_blank">GitHub!</a
    >
  {/snippet}
  {@render credit(
    "Jordan",
    "Frontend Development & CI/CD",
    "Responsible for the look and feel of Mods Together, as well as the deployment of it to your devices!",
    about_jordan,
    jordan,
  )}

  <h2 class="mt-10 text-lg font-semibold">Special thanks</h2>

  {#snippet about_xin_jie()}
    digital art is my favourite hobby and it's been a pleasure to draw all the
    cute and chubby characters around the website! you can find more of my art
    at <a
      class="link"
      href="https://www.instagram.com/footlongburger"
      target="_blank">@footlongburger</a
    > on instagram!
  {/snippet}
  {@render credit(
    "Xin Jie",
    "Artist",
    "The mighty mind behind all the cute characters you see in Mods Together, as well as the logo too!",
    about_xin_jie,
    xin_jie,
  )}

  {#snippet about_nusmods()}
    Mods Together uses data that is painstakingly maintained and gathered by the
    core team <a
      class="link"
      href="https://github.com/nusmodifications"
      target="_blank">@nusmodifications</a
    > and this project would not be possible without the countless hours they have
    spent to create such a good product in the first place! Be sure to show them lots
    of love!
  {/snippet}
  {@render credit(
    "Team @nusmodifications",
    "Creators of NUSMods & NUSMods API",
    "The team that started it all",
    about_nusmods,
    nus_mods_logo,
  )}

  {#snippet about_you()}
    Special Thanks go especially to our friends: Clarissa, Xuan Hao, Wan Xi &
    Halyn for supporting us during this journey. To the community, whether you
    helped test Mods Together during infancy, or were with us when we went
    insane over this project, it would not have been possible without your
    support. Thank you for using Mods Together. We ride together, we mods
    together. 😊
    <p class="mt-2 italic">With love, from Zhuzhen and Jordan</p>
  {/snippet}
  {@render credit(
    "Friends, Community & You. ❤️",
    "Testing and Encouraging",
    "The ones that made it all possible.",
    about_you,
  )}
</div>

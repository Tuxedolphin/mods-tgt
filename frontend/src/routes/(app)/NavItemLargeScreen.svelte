<script lang="ts">
  import { page } from "$app/state";
  import type { NavigationItemProp } from "$lib/types/internal";

  interface NavigationLargeItemInfo {
    information: NavigationItemProp;
  }
  let { information }: NavigationLargeItemInfo = $props();
  let selected = $derived(page.url.pathname.startsWith(information.match ?? information.path));
  const Icon = $derived(information.icon);
</script>

<a
  href={information.path}
  aria-label={information.title}
  aria-current={selected ? "page" : undefined}
  title={information.title}
  class="flex items-center justify-center md:justify-normal gap-1 {selected
    ? 'bg-base-300'
    : 'hover:bg-base-300/50'} rounded-4xl h-12 md:pl-4 md:mr-2 md:w-auto w-full"
>
  <Icon aria-hidden="true" />
  <span class="hidden xl:block">{information.title}</span>
</a>

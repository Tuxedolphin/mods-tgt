<script lang="ts">
  import { page } from "$app/state";
  import type { NavigationItemProp } from "$lib/types/internal";

  interface NavigationLargeItemInfo {
    information: NavigationItemProp;
  }
  let { information }: NavigationLargeItemInfo = $props();
  let selected = $derived(
    page.url.pathname.startsWith(information.match ?? information.path),
  );
  const Icon = $derived(information.icon);
</script>

<a
  href={information.path}
  aria-label={information.title}
  aria-current={selected ? "page" : undefined}
  title={information.title}
  class="flex items-center justify-center gap-1 md:justify-normal {selected
    ? 'bg-base-300'
    : 'hover:bg-base-300/50'} h-12 w-full rounded-4xl md:mr-2 md:w-auto md:pl-4"
>
  <Icon aria-hidden="true" />
  <span class="hidden xl:block">{information.title}</span>
</a>

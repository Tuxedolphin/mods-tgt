<script lang="ts">
  import PageHeading from "#lib/components/PageHeading.svelte";
  import donate from "#lib/assets/mods_tgt_qr.png?enhanced";
</script>

<PageHeading title="Support" heading="Support Mods Together" />

<div class="flex max-w-prose flex-col gap-4">
  <p>
    Mods Together lets you plan your timetable with your friends for free. We
    want to keep it that way, but running the server costs some money.
  </p>
  <p>
    If it has helped you and you would like to buy us a coffee, thank you! Any
    amount is appreciated, within your means. ❤️
  </p>
  <a
    class="w-fit rounded-field"
    href="https://www.buymeacoffee.com/modstgt"
    target="_blank"
    rel="noopener"
    ><img
      alt="Buy us a coffee"
      height="60"
      src="https://img.buymeacoffee.com/button-api/?text=Buy us a coffee&emoji=&slug=modstgt&button_colour=FFDD00&font_colour=000000&font_family=Cookie&outline_colour=000000&coffee_colour=ffffff"
    /></a
  >
  <!-- Nobody can scan the phone they're holding -->
  <figure class="mt-4 max-md:hidden">
    <figcaption class="mb-2 text-sm text-base-content/80">
      Or scan this with your phone:
    </figcaption>
    <enhanced:img
      class="w-48"
      src={donate}
      alt="QR code to donate to Mods Together"
    />
  </figure>
</div>

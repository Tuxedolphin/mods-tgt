<script lang="ts">
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import { safeReturnPath } from "#lib/utils/redirect.js";
  import { get_user_info, login_to_db } from "#lib/utils/db_operations.js";

  interface LoginButtonProps {
    email: string;
    password: string;
    errorMessage: string;
  }
  let loading = $state(false);

  let {
    errorMessage = $bindable<string>(),
    email,
    password,
  }: LoginButtonProps = $props();

  export async function login() {
    if (loading) return;
    const urlParams = new URLSearchParams(window.location.search);
    loading = true;
    const result = await login_to_db(email, password);
    if (result.isOk()) {
      const tt = await get_user_info();

      if (tt.isOk()) {
        const result = tt.value;
        // Accounts from v2.0.1 and earlier have no handle or colour yet

        if (result.username && (!result.handle || !result.colour)) {
          // Welcome user back, and change their stuff
          await goto(resolve("/welcome?action=back"));
          return;
        }

        // this is default: the user does not have any information
        if (!tt.value.username) {
          await goto(resolve("/welcome"));
          return;
        }
      }

      await goto(
        safeReturnPath(urlParams.get("next")) ?? resolve("/(app)/home"),
      );
    } else {
      errorMessage = result.error;
    }
    loading = false;
  }
</script>

<button class="btn mt-4 btn-primary" type="submit" disabled={loading}>
  {loading ? "Logging in…" : "Log in"}
</button>

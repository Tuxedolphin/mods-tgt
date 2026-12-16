import ky from "ky";
import { describe, expect, it } from "vitest";
import { problemMessage } from "./problem";

const FALLBACK = "Something went wrong.";

// Bodies captured from the backend so the tests follow its real responses
const validation = {
  type: "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  title: "One or more validation errors occurred.",
  status: 400,
  errors: { Email: ["The Email field is not a valid e-mail address."] },
  traceId: "00-8822b3223c352af7538be3c3f8c629ed-160012532cfe097f-02",
};
const wrongPassword = {
  type: "AuthException",
  title: "Invalid email or password.",
  status: 401,
  errorCode: "invalid_credentials",
};
const serverError = {
  type: "Exception",
  title: "An unexpected error occurred.",
  status: 500,
};

async function errorFor(status: number, body?: unknown): Promise<unknown> {
  const fetch = async () =>
    new Response(body === undefined ? null : JSON.stringify(body), {
      status,
      headers:
        body === undefined
          ? {}
          : { "content-type": "application/problem+json" },
    });
  return ky
    .get("https://api.example.test/x", { fetch, retry: 0 })
    .then(() => expect.unreachable("request should fail"))
    .catch((error: unknown) => error);
}

describe("problemMessage", () => {
  it("shows the first field error from a validation problem", async () => {
    expect(problemMessage(await errorFor(400, validation), FALLBACK)).toBe(
      "The Email field is not a valid e-mail address.",
    );
  });

  it("shows the title of a client error", async () => {
    expect(problemMessage(await errorFor(401, wrongPassword), FALLBACK)).toBe(
      "Invalid email or password.",
    );
  });

  it("explains rate limiting, which has no body", async () => {
    expect(problemMessage(await errorFor(429), FALLBACK)).toMatch(
      /too many attempts/i,
    );
  });

  it("hides server error details behind the fallback", async () => {
    expect(problemMessage(await errorFor(500, serverError), FALLBACK)).toBe(
      FALLBACK,
    );
  });

  it("says the server is unreachable on network failures", async () => {
    const fetch = async () => {
      throw new TypeError("Failed to fetch");
    };
    const error = await ky
      .get("https://api.example.test/x", { fetch, retry: 0 })
      .catch((e: unknown) => e);
    expect(problemMessage(error, FALLBACK)).toMatch(/can't reach the server/i);
  });

  it("falls back for anything else", () => {
    expect(problemMessage(new Error("boom"), FALLBACK)).toBe(FALLBACK);
  });
});

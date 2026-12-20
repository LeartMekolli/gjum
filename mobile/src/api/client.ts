import createClient from "openapi-fetch";

import type { paths } from "./schema";

// Typed from the API's OpenAPI spec: a wrong path or body shape is a compile error.
export const api = createClient<paths>({
  baseUrl: process.env.EXPO_PUBLIC_API_URL ?? "http://localhost:5080",
});

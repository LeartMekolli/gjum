import { api } from "@/api/client";
import type { components } from "@/api/schema";

export type HealthResponse = components["schemas"]["HealthResponse"];

// 200 and 503 both carry a HealthResponse: on 503 the API is up but a check (the database) failed.
// A network failure throws, which the screen shows as "can't reach the API".
export async function fetchHealth(): Promise<HealthResponse> {
  const { data, error, response } = await api.GET("/health");
  if (data) return data;
  if (response.status === 503 && error) return error;
  throw new Error(`Unexpected health response: ${response.status}`);
}

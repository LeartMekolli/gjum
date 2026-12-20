import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react-native";
import type { ReactNode } from "react";

import { fetchHealth } from "./fetchHealth";
import { HealthStatus } from "./HealthStatus";

jest.mock("./fetchHealth");
const mockFetchHealth = jest.mocked(fetchHealth);

// A fresh client per test so no cached result leaks between tests. No retries, so a failure shows at once.
// gcTime Infinity: the default 5-minute cache-cleanup timer would otherwise keep Jest from exiting.
function renderWithQueryClient(ui: ReactNode) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: Infinity } },
  });
  return render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>);
}

afterEach(() => mockFetchHealth.mockReset());

test("shows checking while loading", async () => {
  mockFetchHealth.mockReturnValue(new Promise(() => {}));

  await renderWithQueryClient(<HealthStatus />);

  expect(screen.getByText("Checking the API…")).toBeOnTheScreen();
});

test("shows healthy when API and database are up", async () => {
  mockFetchHealth.mockResolvedValue({ status: "Healthy", checks: [] });

  await renderWithQueryClient(<HealthStatus />);

  expect(await screen.findByText("API and database are up")).toBeOnTheScreen();
});

test("shows database down when API reports unhealthy", async () => {
  mockFetchHealth.mockResolvedValue({ status: "Unhealthy", checks: [] });

  await renderWithQueryClient(<HealthStatus />);

  expect(await screen.findByText("API is up, but it can't reach the database")).toBeOnTheScreen();
});

test("shows unreachable when request fails", async () => {
  mockFetchHealth.mockRejectedValue(new TypeError("Network request failed"));

  await renderWithQueryClient(<HealthStatus />);

  expect(await screen.findByText("Can't reach the API")).toBeOnTheScreen();
});

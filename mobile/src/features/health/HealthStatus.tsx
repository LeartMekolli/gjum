import { useQuery } from "@tanstack/react-query";
import { Text } from "react-native";

import { fetchHealth } from "./fetchHealth";

export function HealthStatus() {
  const { data, isPending, isError } = useQuery({ queryKey: ["health"], queryFn: fetchHealth });

  let message: string;
  if (isPending) message = "Checking the API…";
  else if (isError) message = "Can't reach the API";
  else if (data.status === "Healthy") message = "API and database are up";
  else message = "API is up, but it can't reach the database";

  return <Text>{message}</Text>;
}

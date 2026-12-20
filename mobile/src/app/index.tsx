import { StyleSheet, View } from "react-native";

import { HealthStatus } from "@/features/health/HealthStatus";

export default function Index() {
  return (
    <View style={styles.container}>
      <HealthStatus />
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: "center",
    justifyContent: "center",
  },
});

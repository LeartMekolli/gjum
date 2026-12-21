import type { ConfigContext, ExpoConfig } from "expo/config";

// GitHub Pages serves the repo under /gjum, so CI exports the web build with EXPO_BASE_URL=/gjum.
// Without it (local dev), the app stays at /.
export default ({ config }: ConfigContext): ExpoConfig => {
  const baseUrl = process.env.EXPO_BASE_URL;

  return {
    ...config,
    name: config.name ?? "mobile",
    slug: config.slug ?? "mobile",
    experiments: baseUrl ? { ...config.experiments, baseUrl } : config.experiments,
  };
};

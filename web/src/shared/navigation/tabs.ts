export const tabIds = ["console", "shelf", "memories", "knowledge", "graph", "persona", "stats", "settings", "scry"] as const;

export type TabId = (typeof tabIds)[number];

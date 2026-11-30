import type {
  KnowledgeListParams,
  KnowledgeSearchParams,
  KnowledgeTopParams,
  KnowledgeVerdict,
} from "../types";

export const knowledgeLimitBounds = { min: 1, max: 500 } as const;

export const knowledgeVerdicts: KnowledgeVerdict[] = ["worked", "failed", "neutral"];

export type KnowledgeView = "top" | "all";

export interface KnowledgeFilters {
  query: string;
  tome: string;
  tag: string;
  actor: string;
  since: string;
  until: string;
  limit: string;
}

export function defaultKnowledgeFilters(): KnowledgeFilters {
  return { query: "", tome: "", tag: "", actor: "", since: "", until: "", limit: "" };
}

export function parseTagList(raw: string): string[] {
  return raw
    .split(",")
    .map((tag) => tag.trim())
    .filter((tag) => tag.length > 0);
}

function parseLimit(raw: string): number | undefined {
  const limit = Number.parseInt(raw, 10);
  return Number.isNaN(limit) ? undefined : limit;
}

export function toKnowledgeListParams(filters: KnowledgeFilters, tome?: string | null): KnowledgeListParams {
  const tags = parseTagList(filters.tag);
  const scopedTome = (tome ?? filters.tome).trim();
  return {
    tome: scopedTome.length > 0 ? scopedTome : undefined,
    tag: tags.length > 0 ? tags : undefined,
    actor: filters.actor.trim().length > 0 ? filters.actor.trim() : undefined,
    since: filters.since.trim().length > 0 ? filters.since.trim() : undefined,
    until: filters.until.trim().length > 0 ? filters.until.trim() : undefined,
    limit: parseLimit(filters.limit),
  };
}

export function toKnowledgeSearchParams(
  filters: KnowledgeFilters,
  tome?: string | null,
): KnowledgeSearchParams {
  const list = toKnowledgeListParams(filters, tome);
  return { q: filters.query.trim(), tome: list.tome, limit: list.limit };
}

export function toKnowledgeTopParams(filters: KnowledgeFilters, tome: string): KnowledgeTopParams {
  const list = toKnowledgeListParams(filters, tome);
  return { tome, limit: list.limit };
}

export function isPristineFilters(filters: KnowledgeFilters): boolean {
  return (
    filters.query.trim() === "" &&
    filters.tome.trim() === "" &&
    filters.tag.trim() === "" &&
    filters.actor.trim() === "" &&
    filters.since.trim() === "" &&
    filters.until.trim() === "" &&
    filters.limit.trim() === ""
  );
}

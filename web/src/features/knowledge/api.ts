import { apiFetch, jsonRequest } from "@/shared/api/client";
import type {
  KnowledgeDetail,
  KnowledgeEdge,
  KnowledgeListParams,
  KnowledgeListResult,
  KnowledgeOutcome,
  KnowledgeRecord,
  KnowledgeSearchParams,
  KnowledgeSearchResult,
  KnowledgeTopParams,
  KnowledgeTopResult,
  LinkKnowledgeInput,
  OutcomeKnowledgeInput,
  PromoteKnowledgeInput,
  PromoteKnowledgeResult,
  UpsertKnowledgeInput,
} from "./types";

export function buildKnowledgeListQuery(params: KnowledgeListParams): string {
  const search = new URLSearchParams();
  if (params.tome) {
    search.set("tome", params.tome);
  }
  if (params.tag?.length) {
    search.set("tag", params.tag.join(","));
  }
  if (params.actor) {
    search.set("actor", params.actor);
  }
  if (params.since) {
    search.set("since", params.since);
  }
  if (params.until) {
    search.set("until", params.until);
  }
  if (params.limit !== undefined) {
    search.set("limit", String(params.limit));
  }
  return search.toString();
}

export function buildKnowledgeSearchQuery(params: KnowledgeSearchParams): string {
  const search = new URLSearchParams();
  search.set("q", params.q);
  if (params.tome) {
    search.set("tome", params.tome);
  }
  if (params.limit !== undefined) {
    search.set("limit", String(params.limit));
  }
  return search.toString();
}

export function fetchKnowledgeList(params: KnowledgeListParams): Promise<KnowledgeListResult> {
  const query = buildKnowledgeListQuery(params);
  return apiFetch<KnowledgeListResult>(query ? `/api/knowledge?${query}` : "/api/knowledge");
}

export function fetchKnowledgeTop(params: KnowledgeTopParams): Promise<KnowledgeTopResult> {
  const query = buildKnowledgeListQuery({ tome: params.tome, limit: params.limit });
  return apiFetch<KnowledgeTopResult>(`/api/knowledge/top?${query}`);
}

export function fetchKnowledgeSearch(params: KnowledgeSearchParams): Promise<KnowledgeSearchResult> {
  return apiFetch<KnowledgeSearchResult>(`/api/knowledge/search?${buildKnowledgeSearchQuery(params)}`);
}

export function fetchKnowledge(id: string): Promise<KnowledgeDetail> {
  return apiFetch<KnowledgeDetail>(`/api/knowledge/${id}`);
}

export function upsertKnowledge(input: UpsertKnowledgeInput): Promise<KnowledgeRecord> {
  return apiFetch<KnowledgeRecord>("/api/knowledge", jsonRequest("POST", input));
}

export function linkKnowledge(id: string, input: LinkKnowledgeInput): Promise<KnowledgeEdge> {
  return apiFetch<KnowledgeEdge>(`/api/knowledge/${id}/link`, jsonRequest("POST", input));
}

export function recordKnowledgeOutcome(id: string, input: OutcomeKnowledgeInput): Promise<KnowledgeOutcome> {
  return apiFetch<KnowledgeOutcome>(`/api/knowledge/${id}/outcome`, jsonRequest("POST", input));
}

export function promoteKnowledge(input: PromoteKnowledgeInput): Promise<PromoteKnowledgeResult> {
  return apiFetch<PromoteKnowledgeResult>("/api/knowledge/promote", jsonRequest("POST", input));
}

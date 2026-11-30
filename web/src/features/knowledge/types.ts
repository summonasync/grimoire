import type { MemoryActor } from "@/shared/api/types";

export type KnowledgeVerdict = "worked" | "failed" | "neutral";

export interface KnowledgeRecord {
  id: string;
  domain: string;
  title: string;
  body: string;
  tags: string[];
  source: string | null;
  confidence: number;
  actor: MemoryActor;
  createdAt: string;
  updatedAt: string;
  version: number;
}

export interface KnowledgeVersion {
  recordId: string;
  version: number;
  title: string;
  body: string;
  tags: string[];
  actor: MemoryActor;
  savedAt: string;
}

export interface KnowledgeEdge {
  id: string;
  fromId: string;
  toId: string;
  relation: string;
  actor: MemoryActor;
  createdAt: string;
}

export interface KnowledgeOutcome {
  id: string;
  recordId: string;
  verdict: string;
  note: string | null;
  actor: MemoryActor;
  createdAt: string;
}

export interface KnowledgeMatch {
  record: KnowledgeRecord;
  score: number;
}

export interface KnowledgeListParams {
  tome?: string;
  tag?: string[];
  actor?: string;
  since?: string;
  until?: string;
  limit?: number;
}

export interface KnowledgeListResult {
  tome: string | null;
  count: number;
  items: KnowledgeRecord[];
}

export interface KnowledgeTopParams {
  tome: string;
  limit?: number;
}

export interface KnowledgeTopResult {
  tome: string;
  count: number;
  items: KnowledgeRecord[];
}

export interface KnowledgeSearchParams {
  q: string;
  tome?: string;
  limit?: number;
}

export interface KnowledgeSearchResult {
  query: string;
  tome: string | null;
  count: number;
  matches: KnowledgeMatch[];
}

export interface KnowledgeDetail {
  record: KnowledgeRecord;
  versions: KnowledgeVersion[];
  edges: KnowledgeEdge[];
  outcomes: KnowledgeOutcome[];
}

export interface UpsertKnowledgeInput {
  title: string;
  body: string;
  tome?: string;
  tags?: string[];
  source?: string;
  confidence?: number;
  id?: string;
}

export interface LinkKnowledgeInput {
  toId: string;
  relation: string;
}

export interface OutcomeKnowledgeInput {
  verdict: KnowledgeVerdict;
  note?: string;
}

export interface PromoteKnowledgeInput {
  sourceMemoryId: string;
  tome?: string;
  title?: string;
  body?: string;
  tags?: string[];
  confidence?: number;
}

export interface NearDuplicate {
  memoryId: string;
  similarity: number;
  snippet: string;
}

export interface PromoteKnowledgeResult {
  record: KnowledgeRecord;
  tome: string;
  nearDuplicates?: NearDuplicate[] | null;
}

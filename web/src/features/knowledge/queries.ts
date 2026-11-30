import {
  buildKnowledgeListQuery,
  buildKnowledgeSearchQuery,
  fetchKnowledge,
  fetchKnowledgeList,
  fetchKnowledgeSearch,
  fetchKnowledgeTop,
} from "./api";
import type {
  KnowledgeListParams,
  KnowledgeSearchParams,
  KnowledgeTopParams,
} from "./types";

export const knowledgeKeys = {
  all: ["knowledge"] as const,
  lists: () => [...knowledgeKeys.all, "list"] as const,
  list: (params: KnowledgeListParams) =>
    [...knowledgeKeys.lists(), buildKnowledgeListQuery(params)] as const,
  top: (params: KnowledgeTopParams) =>
    [...knowledgeKeys.all, "top", buildKnowledgeListQuery({ tome: params.tome, limit: params.limit })] as const,
  search: (params: KnowledgeSearchParams) =>
    [...knowledgeKeys.all, "search", buildKnowledgeSearchQuery(params)] as const,
  detail: (id: string) => [...knowledgeKeys.all, "detail", id] as const,
};

export function knowledgeListQueryOptions(params: KnowledgeListParams) {
  return {
    queryKey: knowledgeKeys.list(params),
    queryFn: () => fetchKnowledgeList(params),
  };
}

export function knowledgeTopQueryOptions(params: KnowledgeTopParams) {
  return {
    queryKey: knowledgeKeys.top(params),
    queryFn: () => fetchKnowledgeTop(params),
  };
}

export function knowledgeSearchQueryOptions(params: KnowledgeSearchParams) {
  return {
    queryKey: knowledgeKeys.search(params),
    queryFn: () => fetchKnowledgeSearch(params),
  };
}

export function knowledgeDetailQueryOptions(id: string) {
  return {
    queryKey: knowledgeKeys.detail(id),
    queryFn: () => fetchKnowledge(id),
  };
}

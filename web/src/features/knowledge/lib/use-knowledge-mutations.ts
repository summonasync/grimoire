"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { linkKnowledge, promoteKnowledge, recordKnowledgeOutcome, upsertKnowledge } from "../api";
import { knowledgeKeys } from "../queries";
import type {
  LinkKnowledgeInput,
  OutcomeKnowledgeInput,
  PromoteKnowledgeInput,
  UpsertKnowledgeInput,
} from "../types";

function useInvalidateKnowledge() {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: knowledgeKeys.all });
  };
}

export function useUpsertKnowledge() {
  const invalidate = useInvalidateKnowledge();
  return useMutation({
    mutationFn: (input: UpsertKnowledgeInput) => upsertKnowledge(input),
    onSuccess: () => invalidate(),
  });
}

export function useLinkKnowledge(id: string) {
  const invalidate = useInvalidateKnowledge();
  return useMutation({
    mutationFn: (input: LinkKnowledgeInput) => linkKnowledge(id, input),
    onSuccess: () => invalidate(),
  });
}

export function useRecordOutcome(id: string) {
  const invalidate = useInvalidateKnowledge();
  return useMutation({
    mutationFn: (input: OutcomeKnowledgeInput) => recordKnowledgeOutcome(id, input),
    onSuccess: () => invalidate(),
  });
}

export function usePromoteKnowledge() {
  const invalidate = useInvalidateKnowledge();
  return useMutation({
    mutationFn: (input: PromoteKnowledgeInput) => promoteKnowledge(input),
    onSuccess: () => invalidate(),
  });
}

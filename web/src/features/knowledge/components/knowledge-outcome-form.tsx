"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { Icon } from "@/shared/ui/icons";
import { knowledgeVerdicts } from "../lib/knowledge-filters";
import { useRecordOutcome } from "../lib/use-knowledge-mutations";
import type { KnowledgeVerdict } from "../types";

interface KnowledgeOutcomeFormProps {
  recordId: string;
  onDone: () => void;
  onCancel: () => void;
}

export function KnowledgeOutcomeForm({ recordId, onDone, onCancel }: KnowledgeOutcomeFormProps) {
  const outcome = useRecordOutcome(recordId);
  const [verdict, setVerdict] = useState<KnowledgeVerdict>("worked");
  const [note, setNote] = useState("");

  const trimmedNote = note.trim();
  const canSave = !outcome.isPending;

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) {
      return;
    }
    outcome.mutate(
      {
        verdict,
        ...(trimmedNote.length > 0 ? { note: trimmedNote } : {}),
      },
      { onSuccess: onDone },
    );
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      <p className="text-xs text-muted">
        Outcomes record how using this knowledge went — they feed future confidence.
      </p>
      <div className="flex flex-wrap gap-3">
        <label className="flex flex-col gap-1">
          <span className="label">Verdict</span>
          <select
            value={verdict}
            onChange={(event) => setVerdict(event.target.value as KnowledgeVerdict)}
            className="field h-9 py-0 text-sm"
          >
            {knowledgeVerdicts.map((entry) => (
              <option key={entry} value={entry}>
                {entry}
              </option>
            ))}
          </select>
        </label>
        <label className="flex min-w-56 flex-1 flex-col gap-1">
          <span className="label">Note</span>
          <input
            type="text"
            value={note}
            onChange={(event) => setNote(event.target.value)}
            placeholder="optional context"
            className="field h-9 py-0 text-sm"
          />
        </label>
      </div>
      {outcome.error && <p className="text-xs text-ember">{outcome.error.message}</p>}
      <div className="flex gap-2">
        <Button type="submit" variant="primary" size="sm" icon="check" disabled={!canSave}>
          {outcome.isPending ? "Recording…" : "Record outcome"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          <Icon name="close" className="size-3.5" />
          Cancel
        </Button>
      </div>
    </form>
  );
}

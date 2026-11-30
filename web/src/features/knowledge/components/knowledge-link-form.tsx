"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { Icon } from "@/shared/ui/icons";
import { useLinkKnowledge } from "../lib/use-knowledge-mutations";

interface KnowledgeLinkFormProps {
  recordId: string;
  onDone: () => void;
  onCancel: () => void;
}

export function KnowledgeLinkForm({ recordId, onDone, onCancel }: KnowledgeLinkFormProps) {
  const link = useLinkKnowledge(recordId);
  const [toId, setToId] = useState("");
  const [relation, setRelation] = useState("");

  const targetId = toId.trim();
  const trimmedRelation = relation.trim();
  const canSave = targetId.length > 0 && trimmedRelation.length > 0 && !link.isPending;

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) {
      return;
    }
    link.mutate({ toId: targetId, relation: trimmedRelation }, { onSuccess: onDone });
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      <p className="text-xs text-muted">
        Edges are directed: this record points at the target through the relation label.
      </p>
      <div className="flex flex-wrap gap-3">
        <label className="flex min-w-56 flex-1 flex-col gap-1">
          <span className="label">Target record id</span>
          <input
            type="text"
            value={toId}
            onChange={(event) => setToId(event.target.value)}
            autoFocus
            placeholder="knowledge record id (guid)"
            aria-required
            className="field h-9 py-0 font-mono text-sm"
          />
        </label>
        <label className="flex w-44 flex-col gap-1">
          <span className="label">Relation</span>
          <input
            type="text"
            value={relation}
            onChange={(event) => setRelation(event.target.value)}
            placeholder="supports, contradicts, supersedes…"
            aria-required
            className="field h-9 py-0 text-sm"
          />
        </label>
      </div>
      {link.error && <p className="text-xs text-ember">{link.error.message}</p>}
      <div className="flex gap-2">
        <Button type="submit" variant="primary" size="sm" icon="link" disabled={!canSave}>
          {link.isPending ? "Linking…" : "Create edge"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          <Icon name="close" className="size-3.5" />
          Cancel
        </Button>
      </div>
    </form>
  );
}

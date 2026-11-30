"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { Icon } from "@/shared/ui/icons";
import { Badge } from "@/shared/ui/badge";
import { parseTagList } from "../lib/knowledge-filters";
import { usePromoteKnowledge } from "../lib/use-knowledge-mutations";
import type { PromoteKnowledgeResult } from "../types";

interface KnowledgePromoteFormProps {
  defaultTome?: string;
  onDone: (recordId: string) => void;
  onCancel: () => void;
}

export function KnowledgePromoteForm({ defaultTome, onDone, onCancel }: KnowledgePromoteFormProps) {
  const promote = usePromoteKnowledge();
  const [sourceMemoryId, setSourceMemoryId] = useState("");
  const [tome, setTome] = useState(defaultTome ?? "");
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [tags, setTags] = useState("");
  const [confidence, setConfidence] = useState("");
  const [result, setResult] = useState<PromoteKnowledgeResult | null>(null);

  const sourceId = sourceMemoryId.trim();
  const parsedConfidence = Number(confidence);
  const confidenceValid =
    confidence.trim() === "" ||
    (Number.isFinite(parsedConfidence) && parsedConfidence >= 0 && parsedConfidence <= 1);
  const canSave = sourceId.length > 0 && confidenceValid && !promote.isPending;
  const nearDuplicates = result?.nearDuplicates ?? [];

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) {
      return;
    }
    const nextTags = parseTagList(tags);
    const trimmedTome = tome.trim();
    const trimmedTitle = title.trim();
    const trimmedBody = body.trim();
    promote.mutate(
      {
        sourceMemoryId: sourceId,
        tags: nextTags,
        ...(trimmedTome.length > 0 ? { tome: trimmedTome } : {}),
        ...(trimmedTitle.length > 0 ? { title: trimmedTitle } : {}),
        ...(trimmedBody.length > 0 ? { body: trimmedBody } : {}),
        ...(confidence.trim() !== "" ? { confidence: parsedConfidence } : {}),
      },
      {
        onSuccess: (promoted) => {
          setResult(promoted);
          setSourceMemoryId("");
          setTitle("");
          setBody("");
          setTags("");
          setConfidence("");
        },
      },
    );
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      <p className="text-xs text-muted">
        Turn a memory into a durable knowledge record. Title, body and tome default to the source
        memory — fill a field only to override it.
      </p>
      <div className="flex flex-wrap gap-3">
        <label className="flex min-w-64 flex-1 flex-col gap-1">
          <span className="label">Source memory id</span>
          <input
            type="text"
            value={sourceMemoryId}
            onChange={(event) => setSourceMemoryId(event.target.value)}
            autoFocus
            placeholder="memory id (guid)"
            aria-required
            className="field h-9 py-0 font-mono text-sm"
          />
        </label>
        <label className="flex min-w-40 flex-1 flex-col gap-1">
          <span className="label">Tome override</span>
          <input
            type="text"
            value={tome}
            onChange={(event) => setTome(event.target.value)}
            placeholder="source memory's tome"
            className="field h-9 py-0 font-mono text-sm"
          />
        </label>
        <label className="flex w-28 flex-col gap-1">
          <span className="label">Confidence</span>
          <input
            type="number"
            min={0}
            max={1}
            step={0.05}
            value={confidence}
            onChange={(event) => setConfidence(event.target.value)}
            placeholder="0.5"
            aria-invalid={!confidenceValid}
            className="field h-9 py-0 text-sm"
          />
        </label>
      </div>
      <div className="flex flex-wrap gap-3">
        <label className="flex min-w-56 flex-1 flex-col gap-1">
          <span className="label">Title override</span>
          <input
            type="text"
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            placeholder="derived from memory content"
            className="field h-9 py-0 text-sm"
          />
        </label>
        <label className="flex flex-1 flex-col gap-1">
          <span className="label">Tags</span>
          <input
            type="text"
            value={tags}
            onChange={(event) => setTags(event.target.value)}
            placeholder="tag1, tag2"
            className="field h-9 py-0 text-sm"
          />
        </label>
      </div>
      <label className="flex flex-col gap-1">
        <span className="label">Body override</span>
        <textarea
          value={body}
          onChange={(event) => setBody(event.target.value)}
          rows={3}
          placeholder="defaults to the source memory content"
          className="field"
        />
      </label>
      {promote.error && <p className="text-xs text-ember">{promote.error.message}</p>}
      {result && (
        <div className="space-y-2 rounded-lg border border-jade/40 bg-jade/10 p-3">
          <p className="flex items-center gap-2 text-xs text-jade">
            <Icon name="check" className="size-3.5" />
            Promoted to tome {result.tome} as{" "}
            <span className="font-mono">{result.record.id}</span>
          </p>
          <Button variant="outline" size="sm" icon="external" onClick={() => onDone(result.record.id)}>
            Open record
          </Button>
          {nearDuplicates.length > 0 && (
            <div className="space-y-1.5 rounded-lg border border-gilt/45 bg-gilt/10 p-2.5">
              <p className="flex items-center gap-1.5 text-xs font-medium text-gilt">
                <Icon name="alert" className="size-3.5" />
                Near duplicates in the source tome — promotion went through, but these memories look
                almost identical:
              </p>
              <ul className="space-y-1.5">
                {nearDuplicates.map((duplicate) => (
                  <li key={duplicate.memoryId} className="flex items-start gap-2">
                    <Badge tone="gilt" className="mt-0.5 shrink-0 tabular-nums">
                      {duplicate.similarity.toFixed(2)}
                    </Badge>
                    <p className="min-w-0 line-clamp-2 text-xs break-words text-muted">
                      {duplicate.snippet}
                    </p>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>
      )}
      <div className="flex gap-2">
        <Button type="submit" variant="primary" size="sm" icon="spark" disabled={!canSave}>
          {promote.isPending ? "Promoting…" : "Promote memory"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          <Icon name="close" className="size-3.5" />
          Close
        </Button>
      </div>
    </form>
  );
}

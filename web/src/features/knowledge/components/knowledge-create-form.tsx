"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/shared/ui/button";
import { Icon } from "@/shared/ui/icons";
import { parseTagList } from "../lib/knowledge-filters";
import { useUpsertKnowledge } from "../lib/use-knowledge-mutations";

interface KnowledgeCreateFormProps {
  defaultTome?: string;
  onDone: (recordId: string) => void;
  onCancel: () => void;
}

export function KnowledgeCreateForm({ defaultTome, onDone, onCancel }: KnowledgeCreateFormProps) {
  const upsert = useUpsertKnowledge();
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [tome, setTome] = useState(defaultTome ?? "");
  const [tags, setTags] = useState("");
  const [source, setSource] = useState("");
  const [confidence, setConfidence] = useState("0.5");

  const trimmedTitle = title.trim();
  const trimmedBody = body.trim();
  const parsedConfidence = Number(confidence);
  const confidenceValid =
    confidence.trim() !== "" && Number.isFinite(parsedConfidence) && parsedConfidence >= 0 && parsedConfidence <= 1;
  const canSave = trimmedTitle.length > 0 && trimmedBody.length > 0 && confidenceValid && !upsert.isPending;

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) {
      return;
    }
    const nextTags = parseTagList(tags);
    const trimmedTome = tome.trim();
    const trimmedSource = source.trim();
    upsert.mutate(
      {
        title: trimmedTitle,
        body: trimmedBody,
        confidence: parsedConfidence,
        tags: nextTags,
        ...(trimmedTome.length > 0 ? { tome: trimmedTome } : {}),
        ...(trimmedSource.length > 0 ? { source: trimmedSource } : {}),
      },
      { onSuccess: (record) => onDone(record.id) },
    );
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      <label className="flex flex-col gap-1">
        <span className="label">Title</span>
        <input
          type="text"
          value={title}
          onChange={(event) => setTitle(event.target.value)}
          autoFocus
          placeholder="A short, findable name for this fact"
          className="field"
        />
      </label>
      <label className="flex flex-col gap-1">
        <span className="label">Body</span>
        <textarea
          value={body}
          onChange={(event) => setBody(event.target.value)}
          rows={4}
          placeholder="What should the agents know?"
          className="field"
        />
      </label>
      <div className="flex flex-wrap gap-3">
        <label className="flex w-24 flex-col gap-1">
          <span className="label">Confidence</span>
          <input
            type="number"
            min={0}
            max={1}
            step={0.05}
            value={confidence}
            onChange={(event) => setConfidence(event.target.value)}
            className="field h-9 py-0 text-sm"
          />
        </label>
        <label className="flex min-w-40 flex-1 flex-col gap-1">
          <span className="label">Tome</span>
          <input
            type="text"
            value={tome}
            onChange={(event) => setTome(event.target.value)}
            placeholder="engine default"
            className="field h-9 py-0 font-mono text-sm"
          />
        </label>
        <label className="flex min-w-40 flex-1 flex-col gap-1">
          <span className="label">Source</span>
          <input
            type="text"
            value={source}
            onChange={(event) => setSource(event.target.value)}
            placeholder="optional provenance"
            className="field h-9 py-0 text-sm"
          />
        </label>
      </div>
      <label className="flex flex-col gap-1">
        <span className="label">Tags</span>
        <input
          type="text"
          value={tags}
          onChange={(event) => setTags(event.target.value)}
          placeholder="tag1, tag2"
          className="field"
        />
      </label>
      {upsert.error && <p className="text-xs text-ember">{upsert.error.message}</p>}
      <div className="flex gap-2">
        <Button type="submit" variant="primary" size="sm" icon="save" disabled={!canSave}>
          {upsert.isPending ? "Writing…" : "Write record"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          <Icon name="close" className="size-3.5" />
          Cancel
        </Button>
      </div>
    </form>
  );
}

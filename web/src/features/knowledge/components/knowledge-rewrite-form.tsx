"use client";

import { useState, type FormEvent } from "react";
import type { KnowledgeRecord } from "../types";
import { Button } from "@/shared/ui/button";
import { Icon } from "@/shared/ui/icons";
import { parseTagList } from "../lib/knowledge-filters";
import { useUpsertKnowledge } from "../lib/use-knowledge-mutations";

interface KnowledgeRewriteFormProps {
  record: KnowledgeRecord;
  onDone: () => void;
  onCancel: () => void;
}

export function KnowledgeRewriteForm({ record, onDone, onCancel }: KnowledgeRewriteFormProps) {
  const upsert = useUpsertKnowledge();
  const [confirming, setConfirming] = useState(false);
  const [title, setTitle] = useState(record.title);
  const [body, setBody] = useState(record.body);
  const [tome, setTome] = useState(record.domain);
  const [tags, setTags] = useState(record.tags.join(", "));
  const [source, setSource] = useState(record.source ?? "");
  const [confidence, setConfidence] = useState(String(record.confidence));

  const trimmedTitle = title.trim();
  const trimmedBody = body.trim();
  const nextTags = parseTagList(tags);
  const trimmedTome = tome.trim();
  const trimmedSource = source.trim();
  const parsedConfidence = Number(confidence);
  const confidenceValid =
    confidence.trim() !== "" &&
    Number.isFinite(parsedConfidence) &&
    parsedConfidence >= 0 &&
    parsedConfidence <= 1;
  const tagsChanged =
    nextTags.length !== record.tags.length || nextTags.some((tag, index) => tag !== record.tags[index]);
  const dirty =
    (trimmedTitle.length > 0 && trimmedTitle !== record.title) ||
    (trimmedBody.length > 0 && trimmedBody !== record.body) ||
    tagsChanged ||
    trimmedTome !== record.domain ||
    trimmedSource !== (record.source ?? "") ||
    (confidenceValid && parsedConfidence !== record.confidence);
  const canSave = trimmedTitle.length > 0 && trimmedBody.length > 0 && confidenceValid && dirty && !upsert.isPending;

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) {
      return;
    }
    if (!confirming) {
      setConfirming(true);
      return;
    }
    upsert.mutate(
      {
        id: record.id,
        title: trimmedTitle,
        body: trimmedBody,
        confidence: parsedConfidence,
        tags: nextTags,
        ...(trimmedTome.length > 0 ? { tome: trimmedTome } : {}),
        ...(trimmedSource.length > 0 ? { source: trimmedSource } : {}),
      },
      { onSuccess: onDone },
    );
  };

  const reset = () => {
    setConfirming(false);
    onCancel();
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3">
      {confirming && (
        <div className="rounded-lg border border-gilt/45 bg-gilt/10 p-3">
          <p className="text-xs text-muted">
            This overwrites the record. Version v{record.version} stays readable in the version
            history and the rewrite lands as v{record.version + 1} under your actor provenance.
          </p>
        </div>
      )}
      <label className="flex flex-col gap-1">
        <span className="label">Title</span>
        <input
          type="text"
          value={title}
          onChange={(event) => setTitle(event.target.value)}
          className="field"
        />
      </label>
      <label className="flex flex-col gap-1">
        <span className="label">Body</span>
        <textarea
          value={body}
          onChange={(event) => setBody(event.target.value)}
          rows={5}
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
        <Button
          type="submit"
          variant={confirming ? "primary" : "outline"}
          size="sm"
          icon="save"
          disabled={!canSave}
        >
          {upsert.isPending
            ? "Rewriting…"
            : confirming
              ? `Confirm rewrite to v${record.version + 1}`
              : "Rewrite"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={reset}>
          <Icon name="close" className="size-3.5" />
          Cancel
        </Button>
      </div>
    </form>
  );
}

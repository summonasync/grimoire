"use client";

import type { KnowledgeRecord } from "../types";
import { cn } from "@/shared/lib/cn";
import { Badge, TomeBadge } from "@/shared/ui/badge";
import { Sigil } from "@/shared/ui/sigil";
import { absoluteTime, actorLabel, relativeTime } from "@/shared/ui/format";

interface KnowledgeRowProps {
  record: KnowledgeRecord;
  selected: boolean;
  onOpen: (id: string) => void;
  score?: number;
}

export function KnowledgeRow({ record, selected, onOpen, score }: KnowledgeRowProps) {
  return (
    <tr
      onClick={() => onOpen(record.id)}
      onKeyDown={(event) => {
        if (event.target !== event.currentTarget) {
          return;
        }
        if (event.key === "Enter" || event.key === " ") {
          event.preventDefault();
          onOpen(record.id);
        }
      }}
      tabIndex={0}
      aria-selected={selected}
      className={cn(
        "cursor-pointer border-b border-border/60 transition-colors last:border-0",
        "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-jade/60",
        selected ? "bg-jade/10" : "hover:bg-foreground/[0.03]",
      )}
    >
      <td className="max-w-md px-3 py-2.5 align-top">
        <p className="line-clamp-2 text-sm leading-snug font-medium">{record.title}</p>
        <p className="mt-1 line-clamp-1 text-xs text-muted">{record.body}</p>
        {(record.tags.length > 0 || score !== undefined) && (
          <p className="mt-1 flex flex-wrap items-center gap-1">
            {score !== undefined && (
              <Badge tone="gilt" title="Full-text match score">
                score {score.toFixed(2)}
              </Badge>
            )}
            {record.tags.slice(0, 4).map((tag) => (
              <span
                key={tag}
                className="rounded border border-border px-1 text-[0.65rem] text-muted"
              >
                #{tag}
              </span>
            ))}
          </p>
        )}
      </td>
      <td className="px-3 py-2.5 align-top whitespace-nowrap">
        <TomeBadge tome={record.domain} />
      </td>
      <td className="px-3 py-2.5 align-top whitespace-nowrap">
        <span className="text-xs text-gilt tabular-nums">
          {Math.round(Math.min(1, Math.max(0, record.confidence)) * 100)}%
        </span>
      </td>
      <td className="px-3 py-2.5 align-top whitespace-nowrap">
        <span className="font-mono text-xs text-muted" title={`${record.version} revision(s)`}>
          v{record.version}
        </span>
      </td>
      <td
        className="px-3 py-2.5 align-top text-xs whitespace-nowrap text-muted tabular-nums"
        title={absoluteTime(record.updatedAt)}
      >
        {relativeTime(record.updatedAt)}
      </td>
      <td className="px-3 py-2.5 align-top">
        <span
          className="flex items-center gap-1.5 text-xs whitespace-nowrap text-muted"
          title={actorLabel(record.actor.alias, record.actor.vendor)}
        >
          <Sigil seed={record.actor.alias} className="size-3.5 shrink-0" />
          {record.actor.alias}
        </span>
      </td>
    </tr>
  );
}

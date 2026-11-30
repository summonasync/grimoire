"use client";

import { useState, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import type { KnowledgeDetail, KnowledgeEdge, KnowledgeOutcome, KnowledgeVersion } from "../types";
import { Badge, TomeBadge, type BadgeTone } from "@/shared/ui/badge";
import { Icon, type IconName } from "@/shared/ui/icons";
import { IconButton } from "@/shared/ui/button";
import { QueryFailure, Skeleton } from "@/shared/ui/honest";
import { Sigil } from "@/shared/ui/sigil";
import { absoluteTime, actorLabel, relativeTime, shortId } from "@/shared/ui/format";
import { knowledgeDetailQueryOptions } from "../queries";
import { KnowledgeLinkForm } from "./knowledge-link-form";
import { KnowledgeOutcomeForm } from "./knowledge-outcome-form";
import { KnowledgeRewriteForm } from "./knowledge-rewrite-form";

interface KnowledgeDetailPanelProps {
  id: string;
  onClose: () => void;
  onOpenRecord: (id: string) => void;
}

type PanelAction = "rewrite" | "link" | "outcome" | null;

function MetaItem({
  icon,
  label,
  children,
}: {
  icon: IconName;
  label: string;
  children: ReactNode;
}) {
  return (
    <div className="flex min-w-0 items-start gap-2 py-1.5">
      <Icon name={icon} className="mt-0.5 size-3.5 shrink-0 text-muted" />
      <div className="min-w-0">
        <p className="text-[0.68rem] tracking-wide text-muted uppercase">{label}</p>
        <p className="text-xs break-words">{children}</p>
      </div>
    </div>
  );
}

const verdictTones: Record<string, BadgeTone> = {
  worked: "jade",
  failed: "ember",
  neutral: "muted",
};

function VerdictBadge({ verdict }: { verdict: string }) {
  return <Badge tone={verdictTones[verdict.toLowerCase()] ?? "neutral"}>{verdict.toLowerCase()}</Badge>;
}

function EdgeRow({
  edge,
  recordId,
  onOpen,
}: {
  edge: KnowledgeEdge;
  recordId: string;
  onOpen: (id: string) => void;
}) {
  const outbound = edge.fromId === recordId;
  const targetId = outbound ? edge.toId : edge.fromId;
  return (
    <li>
      <button
        type="button"
        onClick={() => onOpen(targetId)}
        className="w-full rounded-lg border border-border bg-background/50 p-2.5 text-left transition-colors hover:border-jade/50"
      >
        <div className="flex flex-wrap items-center gap-2">
          <span
            title={outbound ? "Outbound edge" : "Inbound edge"}
            className="flex text-muted"
          >
            <Icon name={outbound ? "arrowRight" : "arrowLeft"} className="size-3.5" />
          </span>
          <Badge tone="neutral">{edge.relation}</Badge>
          <span className="ml-auto font-mono text-[0.65rem] text-muted">{shortId(targetId)}</span>
        </div>
        <p className="mt-1 text-[0.7rem] text-muted" title={absoluteTime(edge.createdAt)}>
          {actorLabel(edge.actor.alias, edge.actor.vendor)} · {relativeTime(edge.createdAt)}
        </p>
      </button>
    </li>
  );
}

function VersionRow({ version }: { version: KnowledgeVersion }) {
  return (
    <li className="rounded-lg border border-border bg-background/50 p-2.5">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-mono text-xs text-gilt">v{version.version}</span>
        <span
          className="flex items-center gap-1.5 text-[0.7rem] text-muted"
          title={actorLabel(version.actor.alias, version.actor.vendor)}
        >
          <Sigil seed={version.actor.alias} className="size-3 shrink-0" />
          {version.actor.alias}
        </span>
        <span
          className="ml-auto text-[0.7rem] text-muted tabular-nums"
          title={absoluteTime(version.savedAt)}
        >
          {relativeTime(version.savedAt)}
        </span>
      </div>
      <p className="mt-1.5 line-clamp-1 text-xs font-medium">{version.title}</p>
      <p className="line-clamp-2 text-xs break-words text-muted">{version.body}</p>
    </li>
  );
}

function OutcomeRow({ outcome }: { outcome: KnowledgeOutcome }) {
  return (
    <li className="rounded-lg border border-border bg-background/50 p-2.5">
      <div className="flex flex-wrap items-center gap-2">
        <VerdictBadge verdict={outcome.verdict} />
        <span
          className="flex items-center gap-1.5 text-[0.7rem] text-muted"
          title={actorLabel(outcome.actor.alias, outcome.actor.vendor)}
        >
          <Sigil seed={outcome.actor.alias} className="size-3 shrink-0" />
          {outcome.actor.alias}
        </span>
        <span
          className="ml-auto text-[0.7rem] text-muted tabular-nums"
          title={absoluteTime(outcome.createdAt)}
        >
          {relativeTime(outcome.createdAt)}
        </span>
      </div>
      {outcome.note && (
        <p className="mt-1.5 text-xs break-words text-foreground/90">{outcome.note}</p>
      )}
    </li>
  );
}

interface DetailBodyProps {
  data: KnowledgeDetail;
  onClose: () => void;
  onOpenRecord: (id: string) => void;
}

function DetailBody({ data, onClose, onOpenRecord }: DetailBodyProps) {
  const [action, setAction] = useState<PanelAction>(null);
  const { record } = data;
  const closeForm = () => setAction(null);

  return (
    <>
      <header className="flex items-center gap-2 border-b border-border px-4 py-3">
        <TomeBadge tome={record.domain} />
        <Badge tone="gilt" className="tabular-nums">
          {Math.round(Math.min(1, Math.max(0, record.confidence)) * 100)}%
        </Badge>
        <span className="font-mono text-[0.7rem] text-muted" title={record.id}>
          v{record.version} · {shortId(record.id)}
        </span>
        <span className="ml-auto flex items-center gap-1">
          <IconButton icon="close" label="Close details" onClick={onClose} size="sm" />
        </span>
      </header>

      <div className="min-h-0 flex-1 overflow-y-auto px-4 py-3">
        <h2 className="line-clamp-2 font-display text-lg leading-snug font-semibold">
          {record.title}
        </h2>

        <p className="mt-3 rounded-lg border border-border bg-background/60 p-3 text-sm leading-relaxed whitespace-pre-wrap">
          {record.body}
        </p>

        {(record.tags.length > 0 || record.source) && (
          <div className="mt-3 flex flex-wrap items-center gap-2">
            {record.tags.map((tag) => (
              <span
                key={tag}
                className="rounded border border-border px-1.5 text-[0.7rem] text-muted"
              >
                #{tag}
              </span>
            ))}
            {record.source && (
              <span className="flex items-center gap-1 text-[0.7rem] text-muted">
                <Icon name="link" className="size-3" />
                <span className="font-mono break-all">{record.source}</span>
              </span>
            )}
          </div>
        )}

        <div className="mt-3 grid grid-cols-2 gap-x-4 border-t border-border pt-2">
          <MetaItem icon="persona" label="Actor">
            {actorLabel(record.actor.alias, record.actor.vendor)}
          </MetaItem>
          <MetaItem icon="clock" label="Created">
            {absoluteTime(record.createdAt)}
          </MetaItem>
          <MetaItem icon="clock" label="Updated">
            {absoluteTime(record.updatedAt)}
          </MetaItem>
          <MetaItem icon="memories" label="Body">
            {record.body.length.toLocaleString()} chars
          </MetaItem>
        </div>

        <div className="mt-4 border-t border-border pt-3">
          {action === "rewrite" ? (
            <KnowledgeRewriteForm
              record={record}
              onDone={closeForm}
              onCancel={closeForm}
            />
          ) : action === "link" ? (
            <KnowledgeLinkForm
              recordId={record.id}
              onDone={closeForm}
              onCancel={closeForm}
            />
          ) : action === "outcome" ? (
            <KnowledgeOutcomeForm
              recordId={record.id}
              onDone={closeForm}
              onCancel={closeForm}
            />
          ) : (
            <div className="flex flex-wrap items-center gap-2">
              <button
                type="button"
                onClick={() => setAction("rewrite")}
                className="inline-flex h-9 items-center gap-2 rounded-lg border border-accent bg-accent px-3 text-sm font-medium text-accent-foreground transition-[filter] hover:brightness-110"
              >
                <Icon name="edit" className="size-4" />
                Rewrite
              </button>
              <button
                type="button"
                onClick={() => setAction("link")}
                className="inline-flex h-9 items-center gap-2 rounded-lg border border-border-strong px-3 text-sm font-medium text-muted transition-colors hover:border-jade hover:text-jade"
              >
                <Icon name="link" className="size-4" />
                Link
              </button>
              <button
                type="button"
                onClick={() => setAction("outcome")}
                className="inline-flex h-9 items-center gap-2 rounded-lg border border-border-strong px-3 text-sm font-medium text-muted transition-colors hover:border-jade hover:text-jade"
              >
                <Icon name="check" className="size-4" />
                Outcome
              </button>
            </div>
          )}
        </div>

        <section className="mt-4 border-t border-border pt-3">
          <h3 className="label mb-2 flex items-center gap-1.5">
            <Icon name="restore" className="size-3.5" />
            Versions ({data.versions.length})
          </h3>
          {data.versions.length === 0 ? (
            <p className="text-xs text-muted">No recorded revisions yet.</p>
          ) : (
            <ul className="space-y-1.5">
              {[...data.versions].reverse().map((version) => (
                <VersionRow key={version.version} version={version} />
              ))}
            </ul>
          )}
        </section>

        <section className="mt-4 border-t border-border pt-3">
          <h3 className="label mb-2 flex items-center gap-1.5">
            <Icon name="link" className="size-3.5" />
            Edges ({data.edges.length})
          </h3>
          {data.edges.length === 0 ? (
            <p className="text-xs text-muted">
              No edges yet — use Link to point this record at a related one.
            </p>
          ) : (
            <ul className="space-y-1.5">
              {data.edges.map((edge) => (
                <EdgeRow key={edge.id} edge={edge} recordId={record.id} onOpen={onOpenRecord} />
              ))}
            </ul>
          )}
        </section>

        <section className="mt-4 border-t border-border pt-3">
          <h3 className="label mb-2 flex items-center gap-1.5">
            <Icon name="check" className="size-3.5" />
            Outcomes ({data.outcomes.length})
          </h3>
          {data.outcomes.length === 0 ? (
            <p className="text-xs text-muted">
              No outcomes yet — record how using this knowledge worked out.
            </p>
          ) : (
            <ul className="space-y-1.5">
              {[...data.outcomes].reverse().map((outcome) => (
                <OutcomeRow key={outcome.id} outcome={outcome} />
              ))}
            </ul>
          )}
        </section>
      </div>
    </>
  );
}

export function KnowledgeDetailPanel({ id, onClose, onOpenRecord }: KnowledgeDetailPanelProps) {
  const detail = useQuery(knowledgeDetailQueryOptions(id));

  return (
    <aside
      aria-label="Knowledge details"
      className="panel sticky top-4 flex max-h-[calc(100dvh-2rem)] min-w-0 flex-col overflow-hidden"
    >
      {detail.isPending ? (
        <>
          <div className="flex items-center justify-end border-b border-border px-2 py-2">
            <IconButton icon="close" label="Close details" onClick={onClose} size="sm" />
          </div>
          <div className="space-y-2 p-4">
            <Skeleton className="h-8" />
            <Skeleton className="h-24" />
            <Skeleton className="h-14" />
            <Skeleton className="h-36" />
          </div>
        </>
      ) : detail.error ? (
        <>
          <div className="flex items-center justify-end border-b border-border px-2 py-2">
            <IconButton icon="close" label="Close details" onClick={onClose} size="sm" />
          </div>
          <div className="p-4">
            <QueryFailure message={detail.error.message} onRetry={() => void detail.refetch()} />
          </div>
        </>
      ) : (
        <DetailBody data={detail.data} onClose={onClose} onOpenRecord={onOpenRecord} />
      )}
    </aside>
  );
}

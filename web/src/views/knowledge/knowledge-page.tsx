"use client";

import { useDeferredValue, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { PageHeader } from "@/shared/ui/page-header";
import { Button } from "@/shared/ui/button";
import { EmptyState, QueryFailure, Skeleton } from "@/shared/ui/honest";
import { Icon } from "@/shared/ui/icons";
import { Panel } from "@/shared/ui/panel";
import { useTomeFilter } from "@/widgets/app-shell/tome-context";
import { KnowledgeCreateForm } from "@/features/knowledge/components/knowledge-create-form";
import { KnowledgePromoteForm } from "@/features/knowledge/components/knowledge-promote-form";
import {
  KnowledgeDetailPanel,
  KnowledgeFilterBar,
  KnowledgeTable,
  defaultKnowledgeFilters,
  isPristineFilters,
  toKnowledgeListParams,
  toKnowledgeSearchParams,
  toKnowledgeTopParams,
  type KnowledgeFilters,
  type KnowledgeView,
} from "@/features/knowledge";
import {
  knowledgeListQueryOptions,
  knowledgeSearchQueryOptions,
  knowledgeTopQueryOptions,
} from "@/features/knowledge/queries";

export function KnowledgePage() {
  const [filters, setFilters] = useState<KnowledgeFilters>(defaultKnowledgeFilters());
  const [view, setView] = useState<KnowledgeView>("top");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [promoting, setPromoting] = useState(false);
  const { tome: railTome } = useTomeFilter();

  const deferredQuery = useDeferredValue(filters.query);
  const effectiveFilters =
    filters.query === deferredQuery ? filters : { ...filters, query: deferredQuery };
  const searching = deferredQuery.trim().length > 0;
  const effectiveTome = railTome ?? (effectiveFilters.tome.trim() || null);
  const pickingTome = !searching && view === "top" && effectiveTome === null;

  const search = useQuery({
    ...knowledgeSearchQueryOptions(toKnowledgeSearchParams(effectiveFilters, effectiveTome)),
    enabled: searching,
  });
  const top = useQuery({
    ...knowledgeTopQueryOptions(toKnowledgeTopParams(effectiveFilters, effectiveTome ?? "")),
    enabled: !searching && view === "top" && effectiveTome !== null,
  });
  const list = useQuery({
    ...knowledgeListQueryOptions(toKnowledgeListParams(effectiveFilters, effectiveTome)),
    enabled: !searching && view === "all",
  });
  const active = searching ? search : view === "top" ? top : list;
  const records = searching
    ? (search.data?.matches.map((match) => match.record) ?? [])
    : view === "top"
      ? (top.data?.items ?? [])
      : (list.data?.items ?? []);
  const scoreById = new Map(
    (search.data?.matches ?? []).map((match) => [match.record.id, match.score]),
  );
  const pristine = isPristineFilters(effectiveFilters) && railTome === null;
  const count = searching
    ? (search.data?.count ?? 0)
    : view === "top"
      ? (top.data?.count ?? 0)
      : (list.data?.count ?? 0);

  const resultLine = searching
    ? `${count.toLocaleString()} match${count === 1 ? "" : "es"} · full-text, ranked by score`
    : view === "top"
      ? `${count.toLocaleString()} record${count === 1 ? "" : "s"} in tome ${top.data?.tome} · ranked by confidence, then recency`
      : `${count.toLocaleString()} record${count === 1 ? "" : "s"}${list.data?.tome ? ` · tome ${list.data.tome}` : " · all tomes"}`;

  return (
    <div className="flex h-full min-h-0 flex-col">
      <PageHeader
        title="Knowledge"
        description="Durable, versioned facts your agents can trust — browse, rank and wire them together."
        actions={
          <>
            <span className="flex items-center gap-1.5 rounded-lg border border-border-strong bg-surface/80 px-2.5 py-1.5 text-xs">
              <Icon name="book" className="size-3.5 text-muted" />
              <span className="text-muted">Tome</span>
              <span className="font-medium">{effectiveTome ?? "all"}</span>
            </span>
            <Button
              variant="outline"
              size="sm"
              icon={promoting ? "close" : "spark"}
              onClick={() => {
                setPromoting((current) => !current);
                setCreating(false);
              }}
            >
              {promoting ? "Cancel" : "Promote memory"}
            </Button>
            <Button
              variant="primary"
              size="sm"
              icon={creating ? "close" : "plus"}
              onClick={() => {
                setCreating((current) => !current);
                setPromoting(false);
              }}
            >
              {creating ? "Cancel" : "Add knowledge"}
            </Button>
          </>
        }
      />

      {creating && (
        <Panel title="New knowledge record" icon="plus" className="mb-4">
          <KnowledgeCreateForm
            defaultTome={effectiveTome ?? undefined}
            onDone={(recordId) => {
              setCreating(false);
              setSelectedId(recordId);
            }}
            onCancel={() => setCreating(false)}
          />
        </Panel>
      )}

      {promoting && (
        <Panel
          title="Promote a memory"
          icon="spark"
          description="Copies a memory into the knowledge store as a durable record."
          className="mb-4"
        >
          <KnowledgePromoteForm
            defaultTome={effectiveTome ?? undefined}
            onDone={(recordId) => {
              setPromoting(false);
              setSelectedId(recordId);
            }}
            onCancel={() => setPromoting(false)}
          />
        </Panel>
      )}

      <KnowledgeFilterBar
        filters={filters}
        view={view}
        searching={searching}
        onChange={(patch) => setFilters((current) => ({ ...current, ...patch }))}
        onReset={() => setFilters(defaultKnowledgeFilters())}
        onViewChange={setView}
      />

      <div className="grid min-h-0 flex-1 gap-4 xl:grid-cols-[minmax(0,1fr)_26rem]">
        <section aria-label="Knowledge list" className="panel min-w-0 overflow-hidden">
          {pickingTome ? (
            <div className="p-4">
              <EmptyState
                icon="knowledge"
                title="Pick a tome to rank"
                reason="Top ranks one tome at a time by confidence, then recency — choose a tome on the rail or type one in the filters."
              />
            </div>
          ) : active.isPending ? (
            <div className="space-y-2 p-4">
              {[0, 1, 2, 3, 4].map((index) => (
                <Skeleton key={index} className="h-14" />
              ))}
            </div>
          ) : active.error ? (
            <div className="p-4">
              <QueryFailure message={active.error.message} onRetry={() => void active.refetch()} />
            </div>
          ) : records.length === 0 ? (
            <div className="p-4">
              {searching ? (
                <EmptyState
                  icon="search"
                  title="No matches"
                  reason={`Nothing in the knowledge store answered "${deferredQuery.trim()}" — try fewer or shorter words.`}
                />
              ) : pristine ? (
                <EmptyState
                  icon="knowledge"
                  title="The knowledge store is empty"
                  reason="No records yet — write one with Add knowledge, promote a memory, or let your agents call the kn_* tools."
                />
              ) : (
                <EmptyState
                  icon="filter"
                  title="Nothing matches these filters"
                  reason="The store returned no records for the current filters — try clearing them."
                  action={{ label: "Reset filters", onClick: () => setFilters(defaultKnowledgeFilters()) }}
                />
              )}
            </div>
          ) : (
            <>
              <div className="flex items-center justify-between border-b border-border px-4 py-2">
                <p className="text-xs text-muted">{resultLine}</p>
              </div>
              <div className="max-h-[calc(100dvh-19rem)] overflow-y-auto">
                <KnowledgeTable
                  records={records}
                  selectedId={selectedId}
                  onOpen={(id) => setSelectedId(id)}
                  scoreOf={searching ? (record) => scoreById.get(record.id) : undefined}
                />
              </div>
            </>
          )}
        </section>

        {selectedId ? (
          <KnowledgeDetailPanel
            id={selectedId}
            onClose={() => setSelectedId(null)}
            onOpenRecord={(id) => setSelectedId(id)}
          />
        ) : (
          <div className="hidden xl:block">
            <EmptyState
              icon="knowledge"
              title="Select a record"
              reason="Pick any row to inspect its body, version history, edges and outcomes — and to rewrite, link or record an outcome."
              className="h-full"
            />
          </div>
        )}
      </div>
    </div>
  );
}

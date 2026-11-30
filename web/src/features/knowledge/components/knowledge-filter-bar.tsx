"use client";

import type { ReactNode } from "react";
import { cn } from "@/shared/lib/cn";
import { Icon } from "@/shared/ui/icons";
import {
  knowledgeLimitBounds,
  type KnowledgeFilters,
  type KnowledgeView,
} from "../lib/knowledge-filters";

interface KnowledgeFilterBarProps {
  filters: KnowledgeFilters;
  view: KnowledgeView;
  searching: boolean;
  onChange: (patch: Partial<KnowledgeFilters>) => void;
  onReset: () => void;
  onViewChange: (view: KnowledgeView) => void;
}

function ViewChip({
  label,
  on,
  disabled,
  onClick,
}: {
  label: string;
  on: boolean;
  disabled?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-pressed={on}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        "rounded-md border px-2 py-1 text-[0.7rem] font-medium transition-colors",
        "disabled:cursor-not-allowed disabled:opacity-45",
        on
          ? "border-jade/55 bg-jade/10 text-foreground"
          : "border-border text-muted hover:border-jade/40 hover:text-foreground",
      )}
    >
      {label}
    </button>
  );
}

function Field({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) {
  return (
    <label className="flex items-center gap-1.5 text-xs text-muted">
      <span className="whitespace-nowrap">{label}</span>
      {children}
    </label>
  );
}

export function KnowledgeFilterBar({
  filters,
  view,
  searching,
  onChange,
  onReset,
  onViewChange,
}: KnowledgeFilterBarProps) {
  const limit = Number.parseInt(filters.limit, 10);
  const limitInvalid = filters.limit !== "" && Number.isNaN(limit);
  const rangeInvalid =
    filters.since.trim() !== "" &&
    filters.until.trim() !== "" &&
    filters.since.trim() > filters.until.trim();

  return (
    <section
      aria-label="Knowledge filters"
      className="panel mb-4 flex flex-wrap items-center gap-x-4 gap-y-2 px-3 py-2.5"
    >
      <label className="relative flex min-w-52 flex-1 items-center">
        <Icon name="search" className="pointer-events-none absolute left-2.5 size-4 text-muted" />
        <input
          type="search"
          value={filters.query}
          onChange={(event) => onChange({ query: event.target.value })}
          placeholder="Full-text search…"
          aria-label="Search knowledge"
          className="field h-9 pl-9"
        />
      </label>

      <fieldset className="flex items-center gap-1.5">
        <legend className="sr-only">View</legend>
        <span className="text-[0.68rem] tracking-wide text-muted uppercase">View</span>
        <ViewChip
          label="top"
          on={view === "top" && !searching}
          disabled={searching}
          onClick={() => onViewChange("top")}
        />
        <ViewChip
          label="all"
          on={view === "all" && !searching}
          disabled={searching}
          onClick={() => onViewChange("all")}
        />
      </fieldset>

      <Field label="Tome">
        <input
          type="text"
          value={filters.tome}
          onChange={(event) => onChange({ tome: event.target.value })}
          placeholder="rail tome"
          aria-label="Tome"
          className="field h-8 w-28 text-xs font-mono"
        />
      </Field>

      <Field label="Tags">
        <input
          type="text"
          value={filters.tag}
          onChange={(event) => onChange({ tag: event.target.value })}
          placeholder="tag1, tag2"
          aria-label="Tags"
          className="field h-8 w-32 text-xs"
        />
      </Field>

      <Field label="Actor">
        <input
          type="text"
          value={filters.actor}
          onChange={(event) => onChange({ actor: event.target.value })}
          placeholder="alias"
          aria-label="Actor alias"
          className="field h-8 w-28 text-xs"
        />
      </Field>

      <Field label="Since">
        <input
          type="date"
          value={filters.since}
          onChange={(event) => onChange({ since: event.target.value })}
          aria-invalid={rangeInvalid}
          aria-label="Created since"
          className="field h-8 w-36 text-xs"
        />
      </Field>

      <Field label="Until">
        <input
          type="date"
          value={filters.until}
          onChange={(event) => onChange({ until: event.target.value })}
          aria-invalid={rangeInvalid}
          aria-label="Created until"
          className="field h-8 w-36 text-xs"
        />
      </Field>

      <Field label="Limit">
        <input
          type="number"
          min={knowledgeLimitBounds.min}
          max={knowledgeLimitBounds.max}
          value={filters.limit}
          onChange={(event) => onChange({ limit: event.target.value })}
          aria-invalid={limitInvalid}
          aria-label="Result limit"
          className="field h-8 w-16 text-xs"
        />
      </Field>

      <button
        type="button"
        onClick={onReset}
        className="flex items-center gap-1 rounded-md border border-border px-2 py-1 text-[0.7rem] text-muted transition-colors hover:border-jade/50 hover:text-jade"
      >
        <Icon name="close" className="size-3" />
        Reset
      </button>
    </section>
  );
}

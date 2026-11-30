"use client";

import type { KnowledgeRecord } from "../types";
import { KnowledgeRow } from "./knowledge-row";

interface KnowledgeTableProps {
  records: KnowledgeRecord[];
  selectedId: string | null;
  onOpen: (id: string) => void;
  scoreOf?: (record: KnowledgeRecord) => number | undefined;
}

const columns = ["Title", "Tome", "Confidence", "Version", "Updated", "Actor"] as const;

export function KnowledgeTable({ records, selectedId, onOpen, scoreOf }: KnowledgeTableProps) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full border-collapse text-left text-sm">
        <thead>
          <tr className="border-b border-border-strong/70">
            {columns.map((column) => (
              <th key={column} className="label px-3 py-2 font-medium whitespace-nowrap">
                {column}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {records.map((record) => (
            <KnowledgeRow
              key={record.id}
              record={record}
              selected={record.id === selectedId}
              onOpen={onOpen}
              score={scoreOf?.(record)}
            />
          ))}
        </tbody>
      </table>
    </div>
  );
}

// Mirrors of the API's C# records (camelCase JSON, enums as strings).

export interface ToolCall { name: string; arguments: string; }

export interface CopilotAnswer {
  answer: string; toolCalls: ToolCall[]; sources: string[]; proposalIds: string[];
  inputTokens: number; outputTokens: number; latencyMs: number; model: string;
}

export interface Proposal {
  id: string; actionType: string; targetId: string; reason: string;
  status: string; createdAt: string; decidedAt?: string; decidedBy?: string;
}

export interface ProposalDecision { proposal: Proposal; executed: boolean; message: string; }

export interface Merchant { id: number; name: string; balance: number; }

export type PayoutStatus ='Queued' | 'Processing' | 'Processed' | 'Failed';

export interface Payout {
  id: string; merchantId: number; amount: number; status: PayoutStatus;
  errorCode?: string | null; attempts: number; createdAt: string; updatedAt: string;
}

export interface TriageReport {
  id: number; windowStart: string; windowEnd: string; findingCount: number;
  findings: string; summary: string; createdAt: string;
}

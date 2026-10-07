import api from "./Api";

export interface UsageTotals {
    calls: number;
    failed: number;
    inputTokens: number;
    outputTokens: number;
    cost: number;
}

export interface UsageItem {
    id: number;
    createdAt: string;
    model: string;
    tone: string | null;
    inputTokens: number | null;
    outputTokens: number | null;
    cost: number | null;
    durationMs: number;
    succeeded: boolean;
    errorMessage: string | null;
}

export interface UsageDetail extends UsageItem {
    text: string;
    observations: string | null;
    comment: string | null;
}

export interface Usage {
    from: string;
    to: string;
    totals: UsageTotals;
    recent: UsageItem[];
}

export const getUsage = async (days: number): Promise<Usage> => {
    try {
        const response = await api.get<Usage>('/usage', { params: { days } });
        return response.data;
    } catch (error) {
        console.error('Error loading usage:', error);
        throw error;
    }
};

export const getUsageById = async (id: number): Promise<UsageDetail> => {
    try {
        const response = await api.get<UsageDetail>(`/usage/${id}`);
        return response.data;
    } catch (error) {
        console.error('Error loading usage detail:', error);
        throw error;
    }
};

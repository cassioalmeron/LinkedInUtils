import api from "./Api";

export interface Prompt {
    id: number;
    code: string;
    name: string;
    content: string;
}

export interface UpdatePromptRequest {
    name: string;
    content: string;
}

export const getPrompts = async (): Promise<Prompt[]> => {
    try {
        const response = await api.get<Prompt[]>('/prompts');
        return response.data;
    } catch (error) {
        console.error('Error loading prompts:', error);
        throw error;
    }
};

export const getPrompt = async (id: number): Promise<Prompt> => {
    try {
        const response = await api.get<Prompt>(`/prompts/${id}`);
        return response.data;
    } catch (error) {
        console.error('Error loading prompt:', error);
        throw error;
    }
};

export const updatePrompt = async (id: number, request: UpdatePromptRequest): Promise<Prompt> => {
    try {
        const response = await api.put<Prompt>(`/prompts/${id}`, request);
        return response.data;
    } catch (error) {
        console.error('Error updating prompt:', error);
        throw error;
    }
};

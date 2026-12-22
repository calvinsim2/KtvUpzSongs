export interface CreateSessionRequest {
    sessionName: string;
}

export interface SessionResponse {
    sessionId: string;
    sessionName: string;
    status: 'OPEN' | 'FINALIZING' | 'CLOSED';
    createdAt: number;
    expiresAt: number;
}
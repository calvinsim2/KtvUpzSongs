export type SessionStatus = 'OPEN' | 'FINALIZING' | 'CLOSED';

export interface CreateSessionRequest {
    sessionName: string;
}

export interface CreateSessionResponse {
    sessionId: string;
    sessionName: string;
    status: SessionStatus;
    createdAt: number;
    expiresAt: number;
}

export interface SessionResponse extends CreateSessionResponse {
    isOpen: boolean;
}

export interface JoinSessionResponse {
    sessionId: string;
    participantId: string;
    expiresAt: number;
}
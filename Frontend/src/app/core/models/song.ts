export interface Song {
    songId: string;
    songTitle: string;
    singerName: string;
    voteCount: number;
    createdAt: number;
}

export interface AddSongRequest {
    songTitle: string;
    singerName: string;
}

export interface VoteRequest {
    participantId: string;
}

export interface MessageResponse {
    message: string;
}

export interface ResultsResponse {
    sessionId: string;
    topSongs: Song[];
    isFinal: boolean;
}
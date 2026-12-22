import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

import {
    Song,
    AddSongRequest,
    VoteRequest,
    MessageResponse,
    ResultsResponse
} from '../models/song';

@Injectable({
    providedIn: 'root'
})
export class SongApi {

    private readonly http = inject(HttpClient);
    private readonly baseUrl = environment.apiUrl;

    getSongs(sessionId: string): Observable<Song[]> {
        return this.http.get<Song[]>(
            `${this.baseUrl}/sessions/${sessionId}/songs`
        );
    }

    addSong(sessionId: string, request: AddSongRequest): Observable<Song> {
        return this.http.post<Song>(
            `${this.baseUrl}/sessions/${sessionId}/songs`,
            request);
    }

    vote(sessionId: string,
         songId: string,
         request: VoteRequest): Observable<MessageResponse> {
        return this.http.post<MessageResponse>(
            `${this.baseUrl}/sessions/${sessionId}/songs/${songId}/vote`,
            request);
    }

    getResults(sessionId: string): Observable<ResultsResponse> {
        return this.http.get<ResultsResponse>(
            `${this.baseUrl}/sessions/${sessionId}/results`);
    }

}
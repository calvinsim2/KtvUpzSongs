import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { CreateSessionRequest, SessionResponse, CreateSessionResponse, JoinSessionResponse } from '../models/session';

@Injectable({
    providedIn: 'root'
})

export class SessionApi {
    private readonly http = inject(HttpClient);

    private readonly baseUrl = environment.apiUrl;

    createSession(request: CreateSessionRequest): Observable<CreateSessionResponse> {
        return this.http.post<CreateSessionResponse>(`${this.baseUrl}/sessions`, request);
    }

    getSession(sessionId: string): Observable<SessionResponse> {
        return this.http.get<SessionResponse>(`${this.baseUrl}/sessions/${sessionId}`)
    }

    joinSession(sessionId: string): Observable<JoinSessionResponse> {
        return this.http.post<JoinSessionResponse>(`${this.baseUrl}/sessions/${sessionId}/join`, null);
    }
}
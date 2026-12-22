import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import {
    CreateSessionRequest,
    SessionResponse
} from '../models/session';

@Injectable({
    providedIn: 'root'
})

export class SessionApi {
    private readonly http = inject(HttpClient);

    private readonly baseUrl = environment.apiUrl;

    createSession(request: CreateSessionRequest): Observable<SessionResponse> {
        return this.http.post<SessionResponse>(`${this.baseUrl}/sessions`, request);
    }
}
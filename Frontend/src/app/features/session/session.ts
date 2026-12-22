import {
    Component,
    DestroyRef,
    inject,
    OnInit,
    signal
} from '@angular/core';

import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import {
    catchError,
    distinctUntilChanged,
    filter,
    finalize,
    map,
    of,
    switchMap,
    takeUntil
} from 'rxjs';

import { SessionApi } from '../../core/services/session-api';
import { ParticipantStore } from '../../core/services/participant-store';
import { SongBoard } from './song-board/song-board';

import {
    SessionResponse,
    JoinSessionResponse
} from '../../core/models/session';

@Component({
    imports: [RouterLink, SongBoard],
    selector: 'app-session',
    styleUrl: './session.css',
    templateUrl: './session.html',
})
export class Session implements OnInit {

    private readonly route = inject(ActivatedRoute);
    private readonly sessionApi = inject(SessionApi);
    private readonly participantStore = inject(ParticipantStore);
    private readonly destroyRef = inject(DestroyRef);

    readonly session = signal<SessionResponse | null>(null);
    readonly participant = signal<JoinSessionResponse | null>(null);

    readonly loading = signal(false);
    readonly joining = signal(false);
    readonly error = signal<string | null>(null);
    readonly warning = signal<string | null>(null);

    ngOnInit(): void {

        this.route.paramMap.pipe(
            map(params => params.get('sessionId')),
            distinctUntilChanged(),
            switchMap(sessionId => {
                this.session.set(null);
                this.participant.set(null);
                this.error.set(null);
                this.warning.set(null);

                if (!sessionId) {
                    this.error.set('Invalid session ID.');
                    return of(null);
                }

                this.loading.set(true);

                return this.sessionApi.getSession(sessionId).pipe(

                    catchError(err => {

                        this.error.set(
                            err.status === 404
                                ? 'Session not found.'
                                : 'Unable to retrieve session.'
                        );

                        return of(null);
                    }),

                    finalize(() => this.loading.set(false))
                );
            }),

            takeUntilDestroyed(this.destroyRef)

        ).subscribe(response => {

            this.session.set(response);

            if (response) {
                this.participant.set(
                    this.participantStore.get(response.sessionId)
                );
            }
        });
    }

    joinSession(): void {

        const currentSession = this.session();

        if (!currentSession ||
            !currentSession.isOpen ||
            this.participant() ||
            this.joining()
        ) {
            return;
        }

        const sessionId = currentSession.sessionId;

        this.joining.set(true);
        this.error.set(null);
        this.warning.set(null);

        this.sessionApi.joinSession(sessionId).pipe(

            takeUntil(
                this.route.paramMap.pipe(
                    filter(params =>
                        params.get('sessionId') !== sessionId
                    )
                )
            ),

            takeUntilDestroyed(this.destroyRef),

            finalize(() => this.joining.set(false))

        ).subscribe({

            next: response => {

                this.participant.set(response);

                const saved = this.participantStore.save(response);

                if (!saved) {
                    this.warning.set(
                        'Participant identity could not be saved. ' +
                        'Refreshing may require joining again.'
                    );
                }
            },

            error: err => {

                if (err.status === 409) {

                    this.session.update(session =>
                        session
                            ? { ...session, isOpen: false }
                            : null
                    );

                    this.error.set('Session has ended.');

                } else {
                    this.error.set('Unable to join session.');
                }
            }
        });
    }

  onSessionEnded(): void {

    this.session.update(session =>
        session
            ? { ...session, isOpen: false }
            : null
    );

    this.error.set('Session has ended.');
  }  
  
}
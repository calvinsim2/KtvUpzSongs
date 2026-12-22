import {
    Component,
    DestroyRef,
    inject,
    input,
    OnInit,
    signal
} from '@angular/core';

import {
    catchError,
    EMPTY,
    exhaustMap,
    takeWhile,
    timer,
    timeout
} from 'rxjs';

import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { SongApi } from '../../../core/services/song-api';
import { ResultsResponse } from '../../../core/models/song';

@Component({
    selector: 'app-session-results',
    imports: [],
    templateUrl: './session-results.html',
    styleUrl: './session-results.css'
})
export class SessionResults implements OnInit {

    private readonly songApi = inject(SongApi);
    private readonly destroyRef = inject(DestroyRef);

    readonly sessionId = input.required<string>();

    readonly results = signal<ResultsResponse | null>(null);

    readonly loading = signal(true);

    readonly error = signal<string | null>(null);

    ngOnInit(): void {
        this.startResultsPolling();
    }

    private startResultsPolling(): void {
        timer(0, 10000).pipe(

            exhaustMap(() =>
                this.songApi.getResults(this.sessionId()).pipe(
                    timeout(15000),
                    catchError(err => {
                        if (err.status === 409 &&
                            (err.error?.message === 'Results are being finalized.' ||
                             err.error?.message === 'Voting is still in progress.')) {
                            this.error.set(null);
                        } else {
                            this.error.set(
                                'Unable to retrieve results. Retrying...'
                            );
                        }

                        return EMPTY;
                    })
                )
            ),

            takeWhile(response => !response.isFinal, true),

            takeUntilDestroyed(this.destroyRef)

        ).subscribe(response => {

            this.error.set(null);

            if (response.isFinal) {

                this.results.set(response);
                this.loading.set(false);

            }
        });
    }
}
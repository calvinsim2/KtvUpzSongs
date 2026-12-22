import {
    Component,
    computed,
    DestroyRef,
    inject,
    input,
    OnInit,
    output,
    signal
} from '@angular/core';

import {
    FormBuilder,
    ReactiveFormsModule,
    Validators
} from '@angular/forms';

import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
    finalize,
    filter,
    timer
} from 'rxjs';

import { SongApi } from '../../../core/services/song-api';
import { Song } from '../../../core/models/song';

@Component({
    selector: 'app-song-board',
    imports: [ReactiveFormsModule],
    templateUrl: './song-board.html',
    styleUrl: './song-board.css'
})
export class SongBoard implements OnInit {

    private readonly songApi = inject(SongApi);
    private readonly formBuilder = inject(FormBuilder);
    private readonly destroyRef = inject(DestroyRef);

    // input.required -> declares that the parent component must provide a value when using this component.
    readonly sessionId = input.required<string>();
    readonly participantId = input.required<string>();
    readonly expiresAt = input.required<number>();

    readonly sessionEnded = output<void>();

    readonly songs = signal<Song[]>([]);
    readonly loading = signal(false);
    readonly adding = signal(false);
    readonly error = signal<string | null>(null);
    readonly votedSongIds = signal<string[]>([]);

    readonly votingSongId = signal<string | null>(null);

    readonly busy = computed(() =>
        this.loading() ||
        this.adding() ||
        this.votingSongId() !== null
    );

    readonly songForm = this.formBuilder.nonNullable.group({
        songTitle: [
            '',
            [Validators.required, 
             Validators.pattern(/\S/),
             Validators.maxLength(200)]
        ],
        singerName: [
            '',
            [Validators.required,
             Validators.pattern(/\S/),
             Validators.maxLength(100)]
        ]
    });

    ngOnInit(): void {
        this.loadSongs();
        this.startSongPolling();
    }

    loadSongs(): void {

        if (this.loading()) {
            return;
        }

        this.loading.set(true);
        this.error.set(null);

        this.songApi.getSongs(this.sessionId()).pipe(
            takeUntilDestroyed(this.destroyRef),
            finalize(() => this.loading.set(false))
        ).subscribe({
            next: songs => this.songs.set(songs),
            error: err => this.handleError(
                err,
                'Unable to retrieve songs.'
            )
        });
    }

    addSong(): void {

        if (this.busy()) {
            return;
        }

        const value = this.songForm.getRawValue();

        const request = {
            songTitle: value.songTitle.trim(),
            singerName: value.singerName.trim()
        };

        if (this.songForm.invalid ||
            !request.songTitle ||
            !request.singerName) {

            this.songForm.markAllAsTouched();
            this.error.set('Provide a valid song title and singer.');
            return;
        }

        if (!this.checkSessionOpen()) {
            return;
        }

        this.adding.set(true);
        this.error.set(null);

        this.songApi.addSong(this.sessionId(), request).pipe(
            takeUntilDestroyed(this.destroyRef),
            finalize(() => this.adding.set(false))
        ).subscribe({
            next: () => {
                this.songForm.reset();
                this.loadSongs();
            },
            error: err => this.handleError(
                err,
                'Unable to suggest song.'
            )
        });
    }

    private checkSessionOpen(): boolean {

        if (Date.now() / 1000 >= this.expiresAt()) {
            this.sessionEnded.emit();
            return false;
        }

        return true;
    }

    private handleError(
        err: HttpErrorResponse,
        fallback: string
    ): void {

        const message =
            typeof err.error?.message === 'string'
                ? err.error.message
                : fallback;

        if (err.status === 409 &&
            message === 'Session has ended.') {

            this.sessionEnded.emit();
        }

        this.error.set(message);
    }

    vote(songId: string): void {

    if (this.busy() ||
        this.votedSongIds().includes(songId)) {
        return;
    }

    if (!this.checkSessionOpen()) {
        return;
    }

    this.votingSongId.set(songId);
    this.error.set(null);

    this.songApi.vote(this.sessionId(),
                      songId,
                      {
                          participantId: this.participantId()
                      })
        .pipe(takeUntilDestroyed(this.destroyRef),
              finalize(() => this.votingSongId.set(null)))
        .subscribe({
        next: () => {

            this.votedSongIds.update(ids => [...ids, songId]);

            this.loadSongs();
        },
        error: err => {

            if (
                err.status === 409 &&
                err.error?.message ===
                    'You have already voted for this song.'
            ) {
                this.votedSongIds.update(ids => [...ids, songId]);
            }

            this.handleError(err, 'Unable to vote for song.');
        }
      });
    }

    private startSongPolling(): void {

        timer(10000, 10000).pipe(filter(() => !this.busy()),
                               takeUntilDestroyed(this.destroyRef))
        .subscribe(() => {
          this.loadSongs();

        });
    }
}
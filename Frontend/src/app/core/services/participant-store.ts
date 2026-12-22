import { Injectable } from '@angular/core';
import { JoinSessionResponse } from '../models/session';

@Injectable({
    providedIn: 'root'
})
export class ParticipantStore {

    private readonly prefix = 'ktvupzsongs:participant:';

    private getKey(sessionId: string): string {
        return `${this.prefix}${sessionId}`;
    }

    save(participant: JoinSessionResponse): boolean {

        try {
            localStorage.setItem(
                this.getKey(participant.sessionId),
                JSON.stringify(participant)
            );

            return true;
        } catch {
            return false;
        }
    }

    get(sessionId: string): JoinSessionResponse | null {

        try {
            const value = localStorage.getItem(
                this.getKey(sessionId)
            );

            if (!value) {
                return null;
            }

            const participant = JSON.parse(value) as JoinSessionResponse;

            if (
                participant?.sessionId !== sessionId ||
                typeof participant.participantId !== 'string' ||
                !participant.participantId ||
                typeof participant.expiresAt !== 'number' ||
                participant.expiresAt <= Date.now() / 1000
            ) {
                this.remove(sessionId);
                return null;
            }

            return participant;

        } catch {
            return null;
        }
    }

    remove(sessionId: string): void {

        try {
            localStorage.removeItem(this.getKey(sessionId));
        } catch {
            // Storage may be unavailable.
        }
    }
}
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';

import { SessionApi } from '../../core/services/session-api';
import { CreateSessionResponse, SessionResponse } from '../../core/models/session';

@Component({
  imports: [ReactiveFormsModule, RouterLink],
  selector: 'app-home',
  styleUrl: './home.css',
  templateUrl: './home.html',
})
export class Home {

  private readonly sessionApi = inject(SessionApi);
  private readonly formBuilder = inject(FormBuilder);

  readonly sessionForm = this.formBuilder.nonNullable.group({
        sessionName: ['', 
          [
            Validators.required,
            Validators.pattern(/\S/),
            Validators.maxLength(100)
        ]
      ]
    });

  loading = signal(false);
  error = signal<string | null>(null);
  createdSession = signal<CreateSessionResponse | null>(null);

  createSession(): void {
     
    console.log("create Session pressed");
    if (this.sessionForm.invalid || this.loading()) {
        return;
    }

    console.log("form is valid");
    this.loading.set(true);
    this.error.set(null);
    this.createdSession.set(null);

    const sessionName = this.sessionForm.get('sessionName')?.value || '';
    console.log("Session name:", sessionName);

    this.sessionApi.createSession({
            sessionName: sessionName.trim()
    }).pipe( finalize(() => this.loading.set(false)))
      .subscribe({
        next: response => {
            this.createdSession.set(response);
        },
        error: err => {
            console.error(err);
            this.error.set('Unable to create session.');
        }
    });
  }
}

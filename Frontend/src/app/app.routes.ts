import { Routes } from '@angular/router';
import { Home } from './features/home/home';
import { Session } from './features/session/session';

export const routes: Routes = [
    {
        path: '',
        component: Home
    },
    {
        path: 'sessions/:sessionId',
        component: Session
    },
    {
        path: '**',
        redirectTo: ''
    }
];

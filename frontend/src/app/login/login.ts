import { API_URL } from '../config/api';
import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login {

  private router = inject(Router);

  username: string = '';
  password: string = '';

  hide: boolean = true;

  showPassword() {
    this.hide = !this.hide;
  }

  async sendUser() {

    const user = {
      username: this.username,
      password: this.password
    };

    try {
      const response = await fetch(`${API_URL}/Auth/login`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json"
        },
        body: JSON.stringify(user)
      });

      if (response.ok) {

        const data = await response.json();

        // Enregistrer le token JWT
        sessionStorage.setItem('token', data.token);

        // Redirection vers Home
        await this.router.navigate(['/home']);

      } else {
        alert("Identifiants incorrects");
      }

    } catch (error) {
      console.error("Erreur de connexion :", error);
    }
  }
}

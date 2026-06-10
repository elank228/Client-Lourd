using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

// URL de base de l'API
var baseUrl = "https://localhost:7202";

// Handler HTTP qui ignore les erreurs de certificat SSL (utile en développement avec localhost)
var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true };

// Client HTTP partagé pour toutes les requêtes vers l'API
var http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };

// Options de désérialisation JSON : insensible à la casse des propriétés
var json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

// Token JWT stocké après connexion, null si l'utilisateur n'est pas connecté
string? token = null;

// Boucle principale du menu interactif
while (true)
{
    Console.WriteLine("\n=== EVENTPRO CONSOLE ===");
    Console.WriteLine("1. Register");
    Console.WriteLine("2. Login");
    Console.WriteLine("3. Liste des événements");
    Console.WriteLine("4. Détail d'un événement");
    Console.WriteLine("5. Créer un événement");
    Console.WriteLine("6. Modifier un événement");
    Console.WriteLine("7. Supprimer un événement");
    Console.WriteLine("8. S'inscrire à un événement");
    Console.WriteLine("9. Se désinscrire d'un événement");
    Console.WriteLine("10. Participants d'un événement");
    Console.WriteLine("0. Quitter");
    Console.Write("\nChoix : ");

    // Lecture du choix et appel de la fonction correspondante
    switch (Console.ReadLine())
    {
        case "1": await Register(); break;
        case "2": await Login(); break;
        case "3": await GetEvents(); break;
        case "4": await GetEvent(); break;
        case "5": await CreateEvent(); break;
        case "6": await UpdateEvent(); break;
        case "7": await DeleteEvent(); break;
        case "8": await RegisterToEvent(); break;
        case "9": await UnregisterFromEvent(); break;
        case "10": await GetParticipants(); break;
        case "0": return; // Quitter l'application
        default: Console.WriteLine("Choix invalide."); break;
    }
}

// Inscription d'un nouvel utilisateur via POST /api/auth/register
async Task Register()
{
    Console.Write("Nom : "); var nom = Console.ReadLine();
    Console.Write("Email : "); var email = Console.ReadLine();
    Console.Write("Mot de passe : "); var mdp = Console.ReadLine();

    // Envoi des données d'inscription en JSON
    var res = await http.PostAsJsonAsync("/api/auth/register", new { nom, email, motDePasse = mdp });
    await PrintResponse(res);
}

// Connexion d'un utilisateur via POST /api/auth/login
// Stocke le token JWT reçu pour les requêtes authentifiées suivantes
async Task Login()
{
    Console.Write("Email : "); var email = Console.ReadLine();
    Console.Write("Mot de passe : "); var mdp = Console.ReadLine();

    var res = await http.PostAsJsonAsync("/api/auth/login", new { email, motDePasse = mdp });
    var body = await res.Content.ReadAsStringAsync();
    if (res.IsSuccessStatusCode)
    {
        // Extraction du token depuis la réponse JSON
        var doc = JsonDocument.Parse(body);
        token = doc.RootElement.GetProperty("token").GetString();

        // Ajout du token JWT dans le header Authorization pour toutes les requêtes suivantes
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        Console.WriteLine($"Connecté ! Token stocké.");
        Console.WriteLine($"Utilisateur : {doc.RootElement.GetProperty("user").GetProperty("nom").GetString()} ({doc.RootElement.GetProperty("user").GetProperty("role").GetString()})");
    }
    else
        Console.WriteLine($"Erreur {(int)res.StatusCode} : {body}");
}

// Récupération de la liste des événements via GET /api/events
// Supporte le filtre par lieu et la pagination
async Task GetEvents()
{
    Console.Write("Lieu (vide = tous) : "); var lieu = Console.ReadLine();
    Console.Write("Page (défaut 1) : "); var page = Console.ReadLine();
    Console.Write("PageSize (défaut 10) : "); var size = Console.ReadLine();

    // Construction des paramètres de la query string
    var query = $"?page={page ?? "1"}&pageSize={size ?? "10"}";

    // Ajout du filtre lieu uniquement s'il est renseigné
    if (!string.IsNullOrWhiteSpace(lieu)) query += $"&lieu={Uri.EscapeDataString(lieu)}";

    var res = await http.GetAsync($"/api/events{query}");
    await PrintResponse(res);
}

// Récupération du détail d'un événement via GET /api/events/{id}
async Task GetEvent()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    var res = await http.GetAsync($"/api/events/{id}");
    await PrintResponse(res);
}

// Création d'un événement via POST /api/events (authentification requise)
async Task CreateEvent()
{
    Console.Write("Titre : "); var titre = Console.ReadLine();
    Console.Write("Description : "); var desc = Console.ReadLine();
    Console.Write("Date (ex: 2025-12-31) : "); var date = Console.ReadLine();
    Console.Write("Lieu : "); var lieu = Console.ReadLine();
    Console.Write("Nombre de places (vide = illimité) : "); var places = Console.ReadLine();

    var body = new
    {
        titre,
        description = desc,
        date = DateTime.Parse(date!),
        lieu,
        // Si le nombre de places est vide, on envoie null (illimité)
        nombreDePlaces = string.IsNullOrWhiteSpace(places) ? (int?)null : int.Parse(places)
    };

    var res = await http.PostAsJsonAsync("/api/events", body);
    await PrintResponse(res);
}

// Modification d'un événement via PUT /api/events/{id} (authentification requise)
// Seuls les champs renseignés sont envoyés, les autres restent null (inchangés)
async Task UpdateEvent()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    Console.Write("Nouveau titre (vide = inchangé) : "); var titre = Console.ReadLine();
    Console.Write("Nouvelle description (vide = inchangée) : "); var desc = Console.ReadLine();
    Console.Write("Nouvelle date (vide = inchangée) : "); var date = Console.ReadLine();
    Console.Write("Nouveau lieu (vide = inchangé) : "); var lieu = Console.ReadLine();
    Console.Write("Nouveau nb places (vide = inchangé) : "); var places = Console.ReadLine();

    // Les champs vides sont envoyés comme null pour ne pas écraser les valeurs existantes
    var body = new
    {
        titre = string.IsNullOrWhiteSpace(titre) ? null : titre,
        description = string.IsNullOrWhiteSpace(desc) ? null : desc,
        date = string.IsNullOrWhiteSpace(date) ? (DateTime?)null : DateTime.Parse(date),
        lieu = string.IsNullOrWhiteSpace(lieu) ? null : lieu,
        nombreDePlaces = string.IsNullOrWhiteSpace(places) ? (int?)null : int.Parse(places)
    };

    var res = await http.PutAsJsonAsync($"/api/events/{id}", body);
    await PrintResponse(res);
}

// Suppression d'un événement via DELETE /api/events/{id} (authentification requise)
async Task DeleteEvent()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    var res = await http.DeleteAsync($"/api/events/{id}");
    Console.WriteLine(res.IsSuccessStatusCode ? "Événement supprimé." : $"Erreur {(int)res.StatusCode}");
}

// Inscription de l'utilisateur connecté à un événement via POST /api/events/{id}/registrations
async Task RegisterToEvent()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    // Body null car l'ID utilisateur est extrait du token JWT côté API
    var res = await http.PostAsync($"/api/events/{id}/registrations", null);
    await PrintResponse(res);
}

// Désinscription de l'utilisateur connecté d'un événement via DELETE /api/events/{id}/registrations
async Task UnregisterFromEvent()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    var res = await http.DeleteAsync($"/api/events/{id}/registrations");
    Console.WriteLine(res.IsSuccessStatusCode ? "Désinscription réussie." : $"Erreur {(int)res.StatusCode}");
}

// Récupération de la liste des participants d'un événement via GET /api/events/{id}/registrations
async Task GetParticipants()
{
    Console.Write("ID de l'événement : "); var id = Console.ReadLine();
    var res = await http.GetAsync($"/api/events/{id}/registrations");
    await PrintResponse(res);
}

// Affiche la réponse HTTP de façon lisible
// Si succès : JSON indenté, sinon : code d'erreur + message
async Task PrintResponse(HttpResponseMessage res)
{
    var body = await res.Content.ReadAsStringAsync();
    if (res.IsSuccessStatusCode)
    {
        // Formatage du JSON avec indentation pour une meilleure lisibilité
        var formatted = JsonSerializer.Serialize(JsonDocument.Parse(body).RootElement, new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(formatted);
    }
    else
        Console.WriteLine($"Erreur {(int)res.StatusCode} : {body}");
}

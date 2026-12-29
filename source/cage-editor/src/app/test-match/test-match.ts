import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, OnChanges, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { DeckListDto } from '../deck-lists/deck-lists-model';
import { DeckListsService } from '../deck-lists/deck-lists-service';
import { GameLevelDto } from '../game-levels/game-levels-model';
import { GameLevelsService } from '../game-levels/game-levels-service';
import { GameModeDto } from '../game-modes/game-modes-model';
import { GameModesService } from '../game-modes/game-modes-service';
import { TitleVersionsService } from '../titles/title-versions-service';
import { MatchConfigurationDto, MatchDto } from './test-match-model';

@Component({
  selector: 'test-match',
  imports: [MatButtonModule, MatProgressSpinnerModule, RouterLink],
  templateUrl: './test-match.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class TestMatch implements OnChanges {
  private readonly http = inject(HttpClient);
  private readonly versionsService = inject(TitleVersionsService);
  private readonly gameModesService = inject(GameModesService);
  private readonly gameLevelsService = inject(GameLevelsService);
  private readonly deckListsService = inject(DeckListsService);
  private loadGeneration = 0;

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameModes = signal<GameModeDto[]>([]);
  readonly gameLevels = signal<GameLevelDto[]>([]);
  readonly deckLists = signal<DeckListDto[]>([]);
  readonly gameModeId = signal('');
  readonly gameLevelId = signal('');
  readonly deckIds = signal<string[]>([]);
  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly matchId = signal('');
  readonly maxPlayers = 8;
  readonly hasValidDecks = computed(() => this.deckLists().some((deck) => deck.isValid));
  readonly selectedLevel = computed(() => this.gameLevels().find((level) => level.id === this.gameLevelId()));
  readonly tooManyPlayers = computed(() => (this.selectedLevel()?.playerCount ?? 0) > this.maxPlayers);
  readonly canStart = computed(() =>
    !this.isLoading() && !this.isSubmitting() && !this.loadFailed() && !this.notFound() &&
    this.gameModes().some((mode) => mode.id === this.gameModeId()) &&
    !!this.selectedLevel() && !this.tooManyPlayers() &&
    this.deckIds().length === this.selectedLevel()?.playerCount &&
    this.deckIds().length > 0 &&
    this.deckIds().every((id) => this.deckLists().some((deck) => deck.id === id && deck.isValid)),
  );

  ngOnChanges(): void {
    const generation = ++this.loadGeneration;
    this.isLoading.set(true);
    this.notFound.set(false);
    this.loadFailed.set(false);
    this.gameModes.set([]);
    this.gameLevels.set([]);
    this.deckLists.set([]);
    this.gameModeId.set('');
    this.gameLevelId.set('');
    this.deckIds.set([]);
    this.matchId.set('');
    void this.load(generation);
  }

  selectMode(id: string): void {
    this.gameModeId.set(id);
    this.matchId.set('');
  }

  private async load(generation: number): Promise<void> {
    const organizationId = this.organizationId();
    const titleId = this.titleId();
    const versionId = this.versionId();
    try {
      const versions = await this.versionsService.loadVersions(organizationId, titleId);
      if (generation !== this.loadGeneration) return;
      if (!versions.some((version) => version.id === versionId)) {
        this.notFound.set(true);
        return;
      }
      const [modes, levels, decks] = await Promise.all([
        this.gameModesService.loadGameModes(organizationId, titleId, versionId),
        this.gameLevelsService.loadGameLevels(organizationId, titleId, versionId),
        this.deckListsService.loadDeckLists(organizationId, titleId, versionId),
      ]);
      if (generation !== this.loadGeneration) return;
      this.gameModes.set(modes);
      this.gameLevels.set(levels);
      this.deckLists.set(decks);
    } catch (error) {
      if (generation !== this.loadGeneration) return;
      console.error('Failed to load test match configuration.', error);
      this.loadFailed.set(true);
    } finally {
      if (generation === this.loadGeneration) this.isLoading.set(false);
    }
  }

  selectLevel(id: string): void {
    this.gameLevelId.set(id);
    const count = this.selectedLevel()?.playerCount ?? 0;
    this.deckIds.set(count > 0 && count <= this.maxPlayers ? Array(count).fill('') : []);
    this.matchId.set('');
  }

  selectDeck(index: number, id: string): void {
    this.deckIds.update((decks) => decks.map((deck, i) => i === index ? id : deck));
    this.matchId.set('');
  }

  async start(): Promise<void> {
    if (!this.canStart()) return;
    this.isSubmitting.set(true);
    this.matchId.set('');
    const generation = this.loadGeneration;
    try {
      const configuration: MatchConfigurationDto = {
        organizationId: this.organizationId(),
        titleId: this.titleId(),
        titleVersionId: this.versionId(),
        gameModeId: this.gameModeId(),
        gameLevelId: this.gameLevelId(),
        players: this.deckIds().map((deckId, playerIndex) => ({
          playerIndex,
          teamIndex: playerIndex,
          playerId: crypto.randomUUID(),
          playerType: 'AI',
          deckId,
        })),
      };
      const match = await firstValueFrom(this.http.post<MatchDto>(
        `${environment.gameBackendUrl.replace(/\/$/, '')}/matches`, configuration,
      ));
      if (generation === this.loadGeneration) this.matchId.set(match.id);
    } catch (error) {
      console.error('Failed to start test match.', error);
    } finally {
      this.isSubmitting.set(false);
    }
  }
}

import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, OnChanges, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ConfirmDeleteDialog } from '../confirm-delete-dialog';
import { TitleVersionsService } from '../titles/title-versions-service';
import { GameLevelDto } from './game-levels-model';
import { GameLevelsService, maximumGameLevels } from './game-levels-service';

@Component({
  selector: 'game-levels',
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule, MatTooltipModule, RouterLink],
  templateUrl: './game-levels.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class GameLevels implements OnChanges {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly gameLevelsService = inject(GameLevelsService);
  private readonly versionsService = inject(TitleVersionsService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameLevels = signal<GameLevelDto[]>([]);
  readonly searchTerm = signal('');
  readonly filteredGameLevels = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    return this.gameLevels().filter((gameLevel) => gameLevel.name.toLowerCase().includes(term));
  });
  readonly isLoading = signal(true);
  readonly isDeleting = signal(false);
  readonly isReadOnly = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly maximumGameLevels = maximumGameLevels;
  private loadGeneration = 0;

  ngOnChanges(): void {
    const generation = ++this.loadGeneration;
    this.isLoading.set(true);
    this.isReadOnly.set(false);
    this.notFound.set(false);
    this.loadFailed.set(false);
    this.gameLevels.set([]);
    void this.loadGameLevels(generation);
  }

  setSearchTerm(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
  }

  private async loadGameLevels(generation: number): Promise<void> {
    try {
      const versions = await this.versionsService.loadVersions(this.organizationId(), this.titleId());
      if (generation !== this.loadGeneration) return;
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.isReadOnly.set(version.isReadOnly);
      const gameLevels = await this.gameLevelsService.loadGameLevels(
        this.organizationId(), this.titleId(), this.versionId(),
      );
      if (generation === this.loadGeneration) this.gameLevels.set(gameLevels);
    } catch (error) {
      if (generation !== this.loadGeneration) return;
      console.error('Failed to load game levels.', error);
      this.loadFailed.set(true);
    } finally {
      if (generation === this.loadGeneration) this.isLoading.set(false);
    }
  }

  async deleteGameLevel(id: string, name: string): Promise<void> {
    if (this.isLoading() || this.isDeleting() || this.isReadOnly()) {
      return;
    }
    const generation = this.loadGeneration;
    const confirmed = await firstValueFrom(
      this.dialog.open(ConfirmDeleteDialog, { data: { name } }).afterClosed(),
    );
    if (!confirmed || generation !== this.loadGeneration || this.isLoading() || this.isDeleting() || this.isReadOnly()) {
      return;
    }
    this.isDeleting.set(true);
    const titleId = this.titleId();
    const versionId = this.versionId();
    try {
      await firstValueFrom(this.http.delete<void>(
        `/organizations/${this.organizationId()}/titles/${titleId}/versions/${versionId}/game-levels/${id}`,
      ));
      const gameLevels = this.gameLevelsService.getGameLevels(titleId, versionId).filter((item) => item.id !== id);
      this.gameLevelsService.setGameLevels(titleId, versionId, gameLevels);
      if (generation === this.loadGeneration) this.gameLevels.set(gameLevels);
    } catch (error) {
      console.error('Failed to delete game level.', error);
    } finally {
      this.isDeleting.set(false);
    }
  }
}

import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ConfirmDeleteDialog } from '../confirm-delete-dialog';
import { TitleVersionsService } from '../titles/title-versions-service';
import { DeckListCardOptionDto, DeckListDto } from './deck-lists-model';
import { DeckListsService, maximumDeckLists } from './deck-lists-service';

@Component({
  selector: 'deck-lists',
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule, MatTooltipModule, RouterLink],
  templateUrl: './deck-lists.html',
  styleUrl: './deck-lists.scss',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class DeckLists implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly deckListsService = inject(DeckListsService);
  private readonly versionsService = inject(TitleVersionsService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly deckLists = signal<DeckListDto[]>([]);
  readonly cardOptions = signal<DeckListCardOptionDto[]>([]);
  readonly searchTerm = signal('');
  readonly filteredDeckLists = computed(() => {
    const searchTerm = this.searchTerm().trim().toLowerCase();
    return this.deckLists().filter((deckList) => deckList.name.toLowerCase().includes(searchTerm));
  });
  readonly isLoading = signal(true);
  readonly isDeleting = signal(false);
  readonly isReadOnly = signal(false);
  readonly notFound = signal(false);
  readonly maximumDeckLists = maximumDeckLists;
  readonly cardNames = computed(
    () => new Map(this.cardOptions().map((card) => [card.id, card.name])),
  );

  ngOnInit(): void {
    void this.loadDeckLists();
  }

  setSearchTerm(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
  }

  async deleteDeckList(deckListId: string, name: string): Promise<void> {
    if (this.isDeleting() || this.isReadOnly()) {
      return;
    }

    const confirmed = await firstValueFrom(
      this.dialog.open(ConfirmDeleteDialog, { data: { name } }).afterClosed(),
    );
    if (!confirmed) {
      return;
    }

    this.isDeleting.set(true);
    try {
      await firstValueFrom(
        this.http.delete<void>(
          `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${this.versionId()}/deck-lists/${deckListId}`,
        ),
      );
      const deckLists = this.deckLists().filter((deckList) => deckList.id !== deckListId);
      this.deckLists.set(deckLists);
      this.deckListsService.setDeckLists(this.titleId(), this.versionId(), deckLists);
    } catch (error) {
      console.error('Failed to delete deck list.', error);
    } finally {
      this.isDeleting.set(false);
    }
  }

  private async loadDeckLists(): Promise<void> {
    this.isLoading.set(true);
    try {
      const [versions, deckLists, cardOptions] = await Promise.all([
        this.versionsService.loadVersions(this.organizationId(), this.titleId()),
        this.deckListsService.loadDeckLists(
          this.organizationId(),
          this.titleId(),
          this.versionId(),
        ),
        this.deckListsService.loadCardOptions(
          this.organizationId(),
          this.titleId(),
          this.versionId(),
        ),
      ]);
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }

      this.isReadOnly.set(version.isReadOnly);
      this.deckLists.set(deckLists);
      this.cardOptions.set(cardOptions);
    } catch (error) {
      console.error('Failed to load deck lists.', error);
      this.deckLists.set([]);
    } finally {
      this.isLoading.set(false);
    }
  }
}

import { Button, Group, Modal, Stack, Text } from '@mantine/core';
import { useEffect, useState, type FormEventHandler, type ReactNode } from 'react';
import { messages } from '../messages/fr';
import { FailureAlert } from './FailureAlert';
import { useFailure, type Failure } from './forms';

export interface FormDialogProps {
  title: string;
  submitLabel: string;
  busy: boolean;
  failure: Failure | null;
  onClose: () => void;
  onReload?: () => Promise<boolean>;
  onSubmit: FormEventHandler<HTMLFormElement>;
  danger?: boolean;
  children: ReactNode;
}

/**
 * Les dialogues sont démontés à la fermeture : le focus est rendu ici au bouton d'origine, ou au titre de la page
 * s'il a disparu avec l'action.
 */
function useReturnFocus() {
  useEffect(() => {
    const trigger = document.activeElement as HTMLElement | null;
    return () => {
      const target = trigger?.isConnected ? trigger : document.querySelector('h1');
      target?.focus();
    };
  }, []);
}

export function FormDialog(props: FormDialogProps) {
  useReturnFocus();
  return (
    <Modal.Root opened onClose={props.onClose} size="lg">
      <Modal.Overlay />
      <Modal.Content>
        {/* « div » : un « header » hors section serait un second repère « banner » sur la page. */}
        <Modal.Header {...{ component: 'div' }}>
          <Modal.Title>{props.title}</Modal.Title>
          <Modal.CloseButton aria-label={messages.common.close} />
        </Modal.Header>
        <Modal.Body>
          <form onSubmit={props.onSubmit} noValidate>
            <Stack>
              {props.children}
              <FailureAlert failure={props.failure} onReload={props.onReload} />
              <Group justify="flex-end">
                <Button variant="default" onClick={props.onClose}>
                  {messages.common.cancel}
                </Button>
                <Button
                  type="submit"
                  loading={props.busy}
                  color={props.danger ? 'red.9' : undefined}
                >
                  {props.submitLabel}
                </Button>
              </Group>
            </Stack>
          </form>
        </Modal.Body>
      </Modal.Content>
    </Modal.Root>
  );
}

/** Confirmation d'une action à effet immédiat. */
export function ConfirmDialog(props: {
  title: string;
  text: string;
  confirmLabel: string;
  action: () => Promise<unknown>;
  onClose: () => void;
  onDone: () => void;
  onReload?: () => Promise<boolean>;
}) {
  const { failure, report, clear } = useFailure(null, []);
  const [busy, setBusy] = useState(false);

  return (
    <FormDialog
      title={props.title}
      submitLabel={props.confirmLabel}
      busy={busy}
      failure={failure}
      danger
      onClose={props.onClose}
      onReload={props.onReload}
      onSubmit={(event) => {
        event.preventDefault();
        setBusy(true);
        clear();
        props.action().then(props.onDone, (error: unknown) => {
          setBusy(false);
          report(error);
        });
      }}
    >
      <Text>{props.text}</Text>
    </FormDialog>
  );
}

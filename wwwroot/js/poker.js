(() => {
  const roomElement = document.querySelector("[data-poker-room]");

  if (!roomElement) {
    return;
  }

  const sessionId = roomElement.dataset.sessionId;
  const nickname = roomElement.dataset.nickname;
  const hubUrl = roomElement.dataset.hubUrl;
  const alertElement = document.getElementById("pokerAlert");
  const sessionStatusElement = document.getElementById("sessionStatus");
  const participantsListElement = document.getElementById("participantsList");
  const revealVotesButton = document.getElementById("revealVotesButton");
  const resetVotesButton = document.getElementById("resetVotesButton");
  const voteButtons = Array.from(document.querySelectorAll(".vote-btn"));
  let selectedVote = null;

  const setControlsDisabled = (disabled) => {
    voteButtons.forEach((button) => {
      button.disabled = disabled;
    });

    if (revealVotesButton) {
      revealVotesButton.disabled = disabled;
    }

    if (resetVotesButton) {
      resetVotesButton.disabled = disabled;
    }
  };

  const setStatus = (message) => {
    if (sessionStatusElement) {
      sessionStatusElement.textContent = message;
    }
  };

  const escapeHtml = (value) =>
    String(value)
      .replaceAll("&", "&amp;")
      .replaceAll("<", "&lt;")
      .replaceAll(">", "&gt;")
      .replaceAll('"', "&quot;")
      .replaceAll("'", "&#39;");

  const getErrorMessage = (error) => {
    if (!error) {
      return "An unexpected error occurred.";
    }

    return error.message || String(error);
  };

  const showAlert = (message) => {
    if (!alertElement) {
      return;
    }

    alertElement.textContent = message;
    alertElement.classList.remove("d-none");
  };

  const hideAlert = () => {
    if (!alertElement) {
      return;
    }

    alertElement.textContent = "";
    alertElement.classList.add("d-none");
  };

  const updateVoteButtonSelection = () => {
    voteButtons.forEach((button) => {
      const isSelected = button.dataset.vote === selectedVote;
      button.classList.toggle("btn-light", isSelected);
      button.classList.toggle("text-dark", isSelected);
      button.classList.toggle("btn-outline-light", !isSelected);
    });
  };

  const renderParticipants = (session, connectionId) => {
    if (!participantsListElement) {
      return;
    }

    const participants = session?.participants ?? [];

    if (!participants.length) {
      participantsListElement.innerHTML = `
        <tr>
          <td colspan="2" class="text-center text-white-50">Waiting for players to join...</td>
        </tr>`;
      return;
    }

    participantsListElement.innerHTML = participants
      .map((participant) => {
        const isCurrentUser = participant.connectionId === connectionId;
        const voteBadgeClass = session.isRevealed && participant.hasVoted
          ? "text-bg-light text-dark"
          : participant.hasVoted
            ? "text-bg-warning text-dark"
            : "text-bg-secondary";

        return `
          <tr class="${isCurrentUser ? "participant-row-current" : ""}">
            <td>
              <span class="fw-semibold">${escapeHtml(participant.nickname)}</span>
              ${isCurrentUser ? '<span class="participant-you">You</span>' : ""}
            </td>
            <td class="text-end">
              <span class="badge rounded-pill ${voteBadgeClass}">${escapeHtml(participant.voteDisplay)}</span>
            </td>
          </tr>`;
      })
      .join("");
  };

  if (!window.signalR) {
    showAlert("The SignalR client could not be loaded, so live poker updates are unavailable.");
    setStatus("Live updates unavailable.");
    return;
  }

  const connection = new window.signalR.HubConnectionBuilder()
    .withUrl(hubUrl)
    .withAutomaticReconnect()
    .build();

  connection.on("SessionUpdated", (session) => {
    const currentParticipant = session?.participants?.find(
      (participant) => participant.connectionId === connection.connectionId);

    if (!currentParticipant?.hasVoted) {
      selectedVote = null;
    } else if (session.isRevealed) {
      selectedVote = currentParticipant.voteDisplay;
    }

    renderParticipants(session, connection.connectionId);
    updateVoteButtonSelection();
    setStatus(session.isRevealed ? "Votes are revealed for this room." : "Votes are hidden until someone reveals the room.");
    hideAlert();
  });

  connection.onreconnecting(() => {
    setControlsDisabled(true);
    setStatus("Reconnecting to the live session...");
  });

  connection.onreconnected(async () => {
    setStatus("Rejoined the live session.");

    try {
      await connection.invoke("JoinSession", sessionId, nickname);
      setControlsDisabled(false);
    } catch (error) {
      showAlert(getErrorMessage(error));
    }
  });

  connection.onclose(() => {
    setControlsDisabled(true);
    setStatus("Disconnected from the live session.");
  });

  const invokeHubMethod = async (methodName, ...args) => {
    try {
      await connection.invoke(methodName, ...args);
      hideAlert();
    } catch (error) {
      showAlert(getErrorMessage(error));
    }
  };

  voteButtons.forEach((button) => {
    button.addEventListener("click", async () => {
      const vote = button.dataset.vote;

      if (!vote) {
        return;
      }

      selectedVote = vote;
      updateVoteButtonSelection();
      await invokeHubMethod("SubmitVote", sessionId, vote);
    });
  });

  if (revealVotesButton) {
    revealVotesButton.addEventListener("click", async () => {
      await invokeHubMethod("RevealVotes", sessionId);
    });
  }

  if (resetVotesButton) {
    resetVotesButton.addEventListener("click", async () => {
      selectedVote = null;
      updateVoteButtonSelection();
      await invokeHubMethod("ResetVotes", sessionId);
    });
  }

  const startConnection = async () => {
    setControlsDisabled(true);

    try {
      await connection.start();
      await connection.invoke("JoinSession", sessionId, nickname);
      setControlsDisabled(false);
      setStatus("Connected to the live session.");
      hideAlert();
    } catch (error) {
      showAlert(getErrorMessage(error));
      setStatus("Unable to connect to the live session.");
    }
  };

  startConnection();
})();
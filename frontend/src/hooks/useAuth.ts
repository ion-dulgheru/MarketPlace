import { useState, useEffect } from "react";
import {
  isLoggedIn,
  isAdmin as checkIsAdmin,
  getUserRole,
  getCurrentUserUuid,
  hasMfaClaim,
  isSignedOut,
  subscribeAuth,
} from "@/lib/tokens";
import { ensureSession } from "@/lib/api-client";
import { logoutUser } from "@/api/auth";

export function useAuth() {
  const [loggedIn, setLoggedIn] = useState<boolean>(false);
  const [isAdmin, setIsAdmin] = useState<boolean>(false);
  const [role, setRole] = useState<string | null>(null);
  const [userUuid, setUserUuid] = useState<string | null>(null);
  const [mfaVerified, setMfaVerified] = useState<boolean>(false);
  const [authReady, setAuthReady] = useState<boolean>(false);

  useEffect(() => {
    const sync = () => {
      setLoggedIn(isLoggedIn());
      setIsAdmin(checkIsAdmin());
      setRole(getUserRole());
      setUserUuid(getCurrentUserUuid());
      setMfaVerified(hasMfaClaim());
    };

    sync();

    const unsubscribe = subscribeAuth(() => {
      sync();
      if (!isLoggedIn() && !isSignedOut()) {
        void ensureSession();
      }
    });

    if (!isLoggedIn() && !isSignedOut()) {
      void ensureSession().finally(() => setAuthReady(true));
    } else {
      setAuthReady(true);
    }

    return unsubscribe;
  }, []);

  const logout = () => {
    void logoutUser();
    setLoggedIn(false);
    setIsAdmin(false);
    setRole(null);
    setUserUuid(null);
    setMfaVerified(false);
  };

  return { loggedIn, isAdmin, role, userUuid, mfaVerified, authReady, logout };
}

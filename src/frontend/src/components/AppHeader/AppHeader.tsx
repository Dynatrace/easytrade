import Logo from "./Logo"
import UserPanel from "./UserPanel"
import { useAuth } from "../../contexts/AuthContext/context"
import VersionInfo from "../version/VersionInfo"
export default function AppHeader() {
    const { isLoggedIn } = useAuth()
    return (
        <header className="app-header">
            <div className="app-header-left">
                <Logo />
                <VersionInfo />
            </div>
            <div className="app-header-right">
                {isLoggedIn && <UserPanel />}
            </div>
        </header>
    )
}
